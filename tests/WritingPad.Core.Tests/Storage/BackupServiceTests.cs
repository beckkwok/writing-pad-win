using System.IO.Compression;
using System.Text;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Tests.Storage;

public sealed class BackupServiceTests
{
    [Fact]
    public async Task CreateAndRestore_RoundTripsNotesAndIgnoresCaches()
    {
        var root = CreateTempDirectory();
        var source = Path.Combine(root, "source");
        var backup = Path.Combine(root, "writingpad-backup.zip");
        var staging = Path.Combine(root, "staging");

        try
        {
            WriteFile(source, "pages.json", "{\"Pages\":[]}");
            WriteFile(source, "notebooks.json", "{\"Notebooks\":[]}");
            WriteFile(source, "raw-imports/a.bin", "binary-a");
            WriteFile(source, "live-segments/a.json", "{\"Points\":[]}");
            WriteFile(source, "recognition/page-1.json", "{\"PageId\":\"page-1\"}");
            WriteFile(source, "live/last-session.json", "[]");
            WriteFile(source, "cache/page-thumbs/ignore.png", "ignore");
            WriteFile(source, "exports/ignore.png", "ignore");
            WriteFile(source, "appid.hex", "001122334455");

            var result = await BackupService.CreateAsync(source, backup, "test");
            var manifest = await BackupService.ReadManifestAsync(backup);

            Assert.Equal(6, result.FileCount);
            Assert.Equal(6, manifest.Files.Count);
            Assert.DoesNotContain(manifest.Files, file => file.Path.Contains("cache/", StringComparison.Ordinal));
            Assert.DoesNotContain(manifest.Files, file => file.Path.Contains("exports/", StringComparison.Ordinal));
            Assert.DoesNotContain(manifest.Files, file => file.Path == "appid.hex");

            await BackupService.RestoreToStagingAsync(backup, staging);

            Assert.Equal("{\"Pages\":[]}", await File.ReadAllTextAsync(Path.Combine(staging, "pages.json")));
            Assert.Equal("{\"Notebooks\":[]}", await File.ReadAllTextAsync(Path.Combine(staging, "notebooks.json")));
            Assert.Equal("binary-a", await File.ReadAllTextAsync(Path.Combine(staging, "raw-imports", "a.bin")));
            Assert.Equal("{\"PageId\":\"page-1\"}", await File.ReadAllTextAsync(Path.Combine(staging, "recognition", "page-1.json")));
            Assert.True(File.Exists(Path.Combine(staging, "live", "last-session.json")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Restore_RejectsChecksumMismatch()
    {
        var root = CreateTempDirectory();
        var source = Path.Combine(root, "source");
        var backup = Path.Combine(root, "writingpad-backup.zip");

        try
        {
            WriteFile(source, "raw-imports/a.bin", "good");
            await BackupService.CreateAsync(source, backup);

            using (var archive = ZipFile.Open(backup, ZipArchiveMode.Update))
            {
                var entry = archive.GetEntry("raw-imports/a.bin")!;
                entry.Delete();
                var replacement = archive.CreateEntry("raw-imports/a.bin");
                await using var stream = replacement.Open();
                await stream.WriteAsync(Encoding.UTF8.GetBytes("tampered"));
            }

            await Assert.ThrowsAsync<InvalidDataException>(
                () => BackupService.RestoreToStagingAsync(backup, Path.Combine(root, "staging")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ReadManifest_RejectsMissingManifest()
    {
        var root = CreateTempDirectory();
        var backup = Path.Combine(root, "writingpad-backup.zip");

        try
        {
            using (var archive = ZipFile.Open(backup, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("pages.json");
                await using var stream = entry.Open();
                await stream.WriteAsync(Encoding.UTF8.GetBytes("{}"));
            }

            await Assert.ThrowsAsync<InvalidDataException>(
                () => BackupService.ReadManifestAsync(backup));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Create_PreservesNonEmptyPreviousBackupAsBak()
    {
        var root = CreateTempDirectory();
        var source = Path.Combine(root, "source");
        var backup = Path.Combine(root, "writingpad-backup.zip");

        try
        {
            WriteFile(source, "pages.json", "{\"Pages\":[]}");
            await BackupService.CreateAsync(source, backup);
            var firstBackup = await File.ReadAllBytesAsync(backup);

            WriteFile(source, "pages.json", "{\"Pages\":[{\"Id\":\"new\"}]}");
            await BackupService.CreateAsync(source, backup);

            Assert.True(File.Exists($"{backup}.bak"));
            Assert.Equal(firstBackup, await File.ReadAllBytesAsync($"{backup}.bak"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Create_ReplacesEmptyPreviousBackupWithoutBak()
    {
        var root = CreateTempDirectory();
        var source = Path.Combine(root, "source");
        var backup = Path.Combine(root, "writingpad-backup.zip");

        try
        {
            WriteFile(source, "pages.json", "{\"Pages\":[]}");
            await File.WriteAllBytesAsync(backup, []);

            await BackupService.CreateAsync(source, backup);

            Assert.False(File.Exists($"{backup}.bak"));
            Assert.True(File.Exists(backup));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-backup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static void WriteFile(string root, string relativePath, string content)
    {
        var path = Path.Combine(root, relativePath);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, content);
    }
}


