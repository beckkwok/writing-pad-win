using System.Text.Json;
using WritingPad.Core.Live;
using WritingPad.Core.Pages;

namespace WritingPad.Core.Storage;

public sealed record StorageMigrationState(
    int TargetSchemaVersion,
    DateTimeOffset CompletedAt,
    string BackupPath,
    int PagesMigrated,
    int LiveSegmentsMigrated)
{
    public int NotebooksMigrated { get; init; }
}

public static class StorageMigrationService
{
    public const string MarkerFileName = "migration.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static async Task<StorageMigrationState> MigrateAsync(
        string root,
        string? backupPath = null,
        CancellationToken cancellationToken = default)
    {
        var source = Path.GetFullPath(root);
        if (!Directory.Exists(source))
        {
            throw new DirectoryNotFoundException($"WritingPad data directory not found: {source}");
        }

        var backup = backupPath ?? Path.Combine(
            source,
            "backups",
            $"pre-migration-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.zip");
        await BackupService.CreateAsync(source, backup, "migration", cancellationToken);

        var pagesMigrated = 0;
        var pagesPath = Path.Combine(source, "pages.json");
        if (File.Exists(pagesPath))
        {
            var store = await PageStore.LoadAsync(pagesPath);
            await store.SaveAsync(pagesPath);
            pagesMigrated = store.Pages.Count;
        }

        var notebooksMigrated = 0;
        var notebooksPath = Path.Combine(source, "notebooks.json");
        if (File.Exists(notebooksPath))
        {
            var notebooks = await NotebookStore.LoadAsync(notebooksPath);
            await notebooks.SaveAsync(notebooksPath);
            notebooksMigrated = notebooks.Notebooks.Count;
        }

        var liveSegmentsMigrated = 0;
        var liveSegmentsDirectory = Path.Combine(source, "live-segments");
        if (Directory.Exists(liveSegmentsDirectory))
        {
            foreach (var segmentPath in Directory.EnumerateFiles(liveSegmentsDirectory, "*.json"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var segment = await LiveSegmentSerializer.LoadAsync(segmentPath);
                await LiveSegmentSerializer.SaveAsync(segmentPath, segment);
                liveSegmentsMigrated++;
            }
        }

        var state = new StorageMigrationState(
            StorageSchema.CurrentVersion,
            DateTimeOffset.UtcNow,
            backup,
            pagesMigrated,
            liveSegmentsMigrated)
        {
            NotebooksMigrated = notebooksMigrated
        };
        await File.WriteAllTextAsync(
            Path.Combine(source, MarkerFileName),
            JsonSerializer.Serialize(state, JsonOptions),
            cancellationToken);
        return state;
    }
}


