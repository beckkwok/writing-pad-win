using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WritingPad.Core.Live;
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
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var points = document.FlattenPoints().ToList();
        var segmentId = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(points))))
            .ToLowerInvariant();
        Directory.CreateDirectory(segmentsDirectory);
        var segmentPath = Path.Combine(segmentsDirectory, $"{segmentId}.json");
        await LiveSegmentSerializer.SaveAsync(
            segmentPath,
            new LiveSegmentFile(segmentId, now, points));

        Directory.CreateDirectory(editablePagesDirectory);
        await EditablePageStore.SaveAsync(
            Path.Combine(editablePagesDirectory, $"{document.PageId}.json"),
            document);

        var page = store.ReplaceSegments(document.PageId, [segmentId], now)
            ?? throw new KeyNotFoundException($"Page {document.PageId} was not found.");
        await store.SaveAsync(pagesPath);
        return page;
    }
}
