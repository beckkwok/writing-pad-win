using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WritingPad.Core.Live;
using WritingPad.Core.Recorded;
using WritingPad.Core.Pages;

namespace WritingPad.Core.Editing;

public static class EditablePageInPlaceSaver
{
    public static async Task<PageDefinition> SaveAsync(
        EditablePageDocument document,
        PageStore store,
        string segmentsDirectory,
        string editablePagesDirectory,
        string pagesPath,
        DateTimeOffset now)
    {
        var pageIndex = store.Pages.FindIndex(page => page.Id == document.PageId);
        if (pageIndex < 0)
        {
            throw new KeyNotFoundException($"Page {document.PageId} was not found.");
        }

        var oldPage = store.Pages[pageIndex];
        var points = document.FlattenPoints().ToList();
        var segmentId = CreateSegmentId(document.PageId, points);
        Directory.CreateDirectory(segmentsDirectory);
        Directory.CreateDirectory(editablePagesDirectory);

        var segmentPath = Path.Combine(segmentsDirectory, $"{segmentId}.json");
        var editablePath = Path.Combine(editablePagesDirectory, $"{document.PageId}.json");
        var previousSegment = File.Exists(segmentPath)
            ? await File.ReadAllBytesAsync(segmentPath)
            : null;
        var previousEditable = File.Exists(editablePath)
            ? await File.ReadAllBytesAsync(editablePath)
            : null;
        var previousPages = File.Exists(pagesPath)
            ? await File.ReadAllBytesAsync(pagesPath)
            : null;

        try
        {
            await LiveSegmentSerializer.SaveAsync(
                segmentPath,
                new LiveSegmentFile(segmentId, now, points));
            await EditablePageStore.SaveAsync(editablePath, document);

            store.ReplaceSegments(document.PageId, [segmentId], now);
            await store.SaveAsync(pagesPath);
            return store.Pages[pageIndex];
        }
        catch
        {
            store.Pages[pageIndex] = oldPage;
            RestoreFile(segmentPath, previousSegment);
            RestoreFile(editablePath, previousEditable);
            RestoreFile(pagesPath, previousPages);
            throw;
        }
    }

    private static string CreateSegmentId(string pageId, IReadOnlyList<RecordedPoint> points)
    {
        var input = $"{pageId}\n{JsonSerializer.Serialize(points)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)))
            .ToLowerInvariant();
    }

    private static void RestoreFile(string path, byte[]? previous)
    {
        try
        {
            if (previous is null)
            {
                DeleteIfExists(path);
                return;
            }

            var temporaryPath = $"{path}.{Guid.NewGuid():N}.restore";
            try
            {
                File.WriteAllBytes(temporaryPath, previous);
                File.Move(temporaryPath, path, overwrite: true);
            }
            finally
            {
                DeleteIfExists(temporaryPath);
            }
        }
        catch
        {
            // Best-effort rollback; the original exception is more important.
        }
    }

    private static void DeleteIfExists(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }
}


