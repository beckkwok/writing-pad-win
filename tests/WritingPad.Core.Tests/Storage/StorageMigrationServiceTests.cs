using System.Text.Json;
using WritingPad.Core.Live;
using WritingPad.Core.Pages;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Tests.Storage;

public sealed class StorageMigrationServiceTests
{
    [Fact]
    public async Task MigrateAsync_VersionsExistingDocumentsAndCreatesBackup()
    {
        var root = CreateTempDirectory();
        try
        {
            WriteFile(
                root,
                "pages.json",
                """
                {
                  "Pages": [
                    {
                      "Id": "page-1",
                      "SegmentIds": ["segment-a"],
                      "CreatedAt": "2026-12-03T00:00:00+00:00",
                      "UpdatedAt": "2026-12-03T00:00:00+00:00"
                    }
                  ]
                }
                """);
            WriteFile(
                root,
                "live-segments/segment-a.json",
                """
                {
                  "Id": "segment-a",
                  "CreatedAt": "2026-12-03T00:00:00+00:00",
                  "Points": []
                }
                """);
            WriteFile(root, "raw-imports/a.bin", "raw");
            WriteFile(
                root,
                "notebooks.json",
                """
                {
                  "Notebooks": [
                    {
                      "Id": "notebook-1",
                      "Title": "Work",
                      "SortOrder": 0,
                      "PageIds": [],
                      "CreatedAt": "2026-12-03T00:00:00+00:00",
                      "UpdatedAt": "2026-12-03T00:00:00+00:00"
                    }
                  ]
                }
                """);

            var result = await StorageMigrationService.MigrateAsync(root);

            Assert.Equal(StorageSchema.CurrentVersion, result.TargetSchemaVersion);
            Assert.Equal(1, result.NotebooksMigrated);
            Assert.True(File.Exists(result.BackupPath));
            Assert.True(File.Exists(Path.Combine(root, StorageMigrationService.MarkerFileName)));
            Assert.Contains("\"SchemaVersion\": 1", await File.ReadAllTextAsync(Path.Combine(root, "pages.json")));
            Assert.Contains(
                "\"SchemaVersion\": 1",
                await File.ReadAllTextAsync(Path.Combine(root, "live-segments", "segment-a.json")));
            Assert.Equal(1, (await PageStore.LoadAsync(Path.Combine(root, "pages.json"))).SchemaVersion);
            Assert.Equal(
                1,
                (await LiveSegmentSerializer.LoadAsync(
                    Path.Combine(root, "live-segments", "segment-a.json"))).SchemaVersion);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task MigrateAsync_IsIdempotent()
    {
        var root = CreateTempDirectory();
        try
        {
            WriteFile(root, "raw-imports/a.bin", "raw");

            var first = await StorageMigrationService.MigrateAsync(root);
            var second = await StorageMigrationService.MigrateAsync(root);

            Assert.Equal(StorageSchema.CurrentVersion, second.TargetSchemaVersion);
            Assert.True(File.Exists(first.BackupPath));
            Assert.True(File.Exists(second.BackupPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task MigrateAsync_RejectsMissingRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), $"writingpad-missing-{Guid.NewGuid():N}");

        await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => StorageMigrationService.MigrateAsync(root));
    }

    [Fact]
    public async Task MigrateAsync_BacksUpBeforeCorruptSegmentFailure()
    {
        var root = CreateTempDirectory();
        try
        {
            WriteFile(root, "live-segments/bad.json", "{not-json");

            var exception = await Assert.ThrowsAsync<JsonException>(
                () => StorageMigrationService.MigrateAsync(root));

            Assert.NotNull(exception);
            Assert.True(Directory.Exists(Path.Combine(root, "backups")));
            Assert.False(File.Exists(Path.Combine(root, StorageMigrationService.MarkerFileName)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-migration-{Guid.NewGuid():N}");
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

