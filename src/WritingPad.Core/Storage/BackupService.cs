using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace WritingPad.Core.Storage;

public sealed record BackupFileEntry(string Path, long Size, string Sha256);

public sealed record BackupManifest(
    int SchemaVersion,
    DateTimeOffset CreatedAt,
    string AppVersion,
    List<BackupFileEntry> Files);

public sealed record BackupResult(string Path, int FileCount, long TotalBytes);

public static class BackupService
{
    public const int CurrentSchemaVersion = 1;
    public const string ManifestEntryName = "manifest.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static async Task<BackupResult> CreateAsync(
        string sourceRoot,
        string destinationPath,
        string appVersion = "unknown",
        CancellationToken cancellationToken = default)
    {
        var source = Path.GetFullPath(sourceRoot);
        if (!Directory.Exists(source))
        {
            throw new DirectoryNotFoundException($"WritingPad data directory not found: {source}");
        }

        var files = EnumerateBackupFiles(source);
        var manifestFiles = new List<BackupFileEntry>();
        var totalBytes = 0L;

        var destination = Path.GetFullPath(destinationPath);
        var destinationDirectory = Path.GetDirectoryName(destination);
        if (!string.IsNullOrWhiteSpace(destinationDirectory))
        {
            Directory.CreateDirectory(destinationDirectory);
        }

        var temporaryPath = $"{destination}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var archive = ZipFile.Open(temporaryPath, ZipArchiveMode.Create))
            {
                foreach (var (absolutePath, relativePath) in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var bytes = await File.ReadAllBytesAsync(absolutePath, cancellationToken);
                    var hash = Hash(bytes);
                    manifestFiles.Add(new BackupFileEntry(relativePath, bytes.Length, hash));
                    totalBytes += bytes.Length;

                    var entry = archive.CreateEntry(relativePath, CompressionLevel.Optimal);
                    await using var stream = entry.Open();
                    await stream.WriteAsync(bytes, cancellationToken);
                }

                var manifest = new BackupManifest(
                    CurrentSchemaVersion,
                    DateTimeOffset.UtcNow,
                    appVersion,
                    manifestFiles);
                var manifestEntry = archive.CreateEntry(ManifestEntryName, CompressionLevel.Optimal);
                await using var manifestStream = manifestEntry.Open();
                await JsonSerializer.SerializeAsync(manifestStream, manifest, JsonOptions, cancellationToken);
            }

            if (File.Exists(destination))
            {
                if (new FileInfo(destination).Length == 0)
                {
                    File.Delete(destination);
                    File.Move(temporaryPath, destination);
                }
                else
                {
                    File.Replace(temporaryPath, destination, $"{destination}.bak", ignoreMetadataErrors: true);
                }
            }
            else
            {
                File.Move(temporaryPath, destination);
            }
        }
        catch
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }

            throw;
        }

        return new BackupResult(destination, manifestFiles.Count, totalBytes);
    }

    public static async Task<BackupManifest> ReadManifestAsync(
        string backupPath,
        CancellationToken cancellationToken = default)
    {
        using var archive = ZipFile.OpenRead(backupPath);
        var manifest = await ReadManifestAsync(archive, cancellationToken);
        ValidateSchema(manifest);
        return manifest;
    }

    public static async Task RestoreToStagingAsync(
        string backupPath,
        string stagingRoot,
        CancellationToken cancellationToken = default)
    {
        using var archive = ZipFile.OpenRead(backupPath);
        var manifest = await ReadManifestAsync(archive, cancellationToken);
        ValidateSchema(manifest);

        var staging = Path.GetFullPath(stagingRoot);
        Directory.CreateDirectory(staging);
        var stagingPrefix = staging.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

        foreach (var file in manifest.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = archive.GetEntry(file.Path)
                ?? throw new InvalidDataException($"Backup is missing {file.Path}.");
            var destination = Path.GetFullPath(
                Path.Combine(staging, file.Path.Replace('/', Path.DirectorySeparatorChar)));
            if (!destination.StartsWith(stagingPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Backup path escapes staging directory: {file.Path}");
            }

            var directory = Path.GetDirectoryName(destination);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await using (var source = entry.Open())
            await using (var target = File.Create(destination))
            {
                await source.CopyToAsync(target, cancellationToken);
            }

            var bytes = await File.ReadAllBytesAsync(destination, cancellationToken);
            if (bytes.Length != file.Size || !Hash(bytes).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(destination);
                throw new InvalidDataException($"Backup checksum failed for {file.Path}.");
            }
        }
    }

    private static List<(string AbsolutePath, string RelativePath)> EnumerateBackupFiles(
        string sourceRoot)
    {
        var files = new List<(string, string)>();
        AddFile("pages.json");
        AddFile("notebooks.json");
        AddDirectory("raw-imports", "*.bin");
        AddDirectory("live-segments", "*.json");
        AddDirectory("recognition", "*.json");
        AddFile(Path.Combine("live", "last-session.json"));

        return files;

        void AddDirectory(string relativeDirectory, string pattern)
        {
            var directory = Path.Combine(sourceRoot, relativeDirectory);
            if (!Directory.Exists(directory))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(directory, pattern))
            {
                AddFile(Path.GetRelativePath(sourceRoot, file));
            }
        }

        void AddFile(string relativePath)
        {
            var absolutePath = Path.Combine(sourceRoot, relativePath);
            if (File.Exists(absolutePath))
            {
                files.Add((absolutePath, relativePath.Replace('\\', '/')));
            }
        }
    }

    private static async Task<BackupManifest> ReadManifestAsync(
        ZipArchive archive,
        CancellationToken cancellationToken)
    {
        var entry = archive.GetEntry(ManifestEntryName)
            ?? throw new InvalidDataException("Backup manifest is missing.");
        await using var stream = entry.Open();
        return await JsonSerializer.DeserializeAsync<BackupManifest>(
                   stream,
                   JsonOptions,
                   cancellationToken)
               ?? throw new InvalidDataException("Backup manifest is invalid.");
    }

    private static void ValidateSchema(BackupManifest manifest)
    {
        if (manifest.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Backup schema {manifest.SchemaVersion} is newer than supported version " +
                $"{CurrentSchemaVersion}.");
        }
    }

    private static string Hash(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }
}


