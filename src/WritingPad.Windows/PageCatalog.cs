using WritingPad.Core.Editing;
using WritingPad.Core.Live;
using WritingPad.Core.Pages;
using WritingPad.Core.Recorded;

namespace WritingPad_Windows;

public sealed record LoadedSegment(ImportSegment Info, RecordedPage Page);

internal sealed class PageCatalog
{
    public static string RootDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WritingPad");

    public static string RawImportsDirectory { get; } = Path.Combine(RootDirectory, "raw-imports");

    public static string LiveSegmentsDirectory { get; } = Path.Combine(RootDirectory, "live-segments");

    public static string PagesPath { get; } = Path.Combine(RootDirectory, "pages.json");

    public static string NotebooksPath { get; } = Path.Combine(RootDirectory, "notebooks.json");

    public static string EditablePagesDirectory { get; } = Path.Combine(RootDirectory, "editable-pages");

    public static string EditHistoryDirectory { get; } = Path.Combine(RootDirectory, "edit-history");

    public static string ExportsDirectory { get; } = Path.Combine(RootDirectory, "exports");

    public static string ThumbnailsDirectory { get; } = Path.Combine(RootDirectory, "cache", "page-thumbs");

    public PageStore Store { get; private set; } = new();

    public IReadOnlyList<LoadedSegment> Segments { get; private set; } = [];

    public IReadOnlyList<PageDefinition> Pages => Store.Pages;

    public static async Task<PageCatalog> LoadAsync()
    {
        var catalog = new PageCatalog
        {
            Store = await PageStore.LoadAsync(PagesPath),
            Segments = await LoadSegmentsAsync()
        };
        return catalog;
    }

    public IReadOnlyList<LoadedSegment> Resolve(PageDefinition page)
    {
        var result = new List<LoadedSegment>();
        foreach (var id in page.SegmentIds)
        {
            var segment = Segments.FirstOrDefault(candidate => candidate.Info.Id == id);
            if (segment is not null)
            {
                result.Add(segment);
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<EditableTextRecord>> ResolveTextsAsync(PageDefinition page)
    {
        var path = Path.Combine(EditablePagesDirectory, $"{page.Id}.json");
        var document = await EditablePageStore.LoadAsync(path);
        return document?.Texts ?? [];
    }

    public int TotalPoints(PageDefinition page)
    {
        return Resolve(page).Sum(segment => segment.Page.Points.Count);
    }

    private static async Task<IReadOnlyList<LoadedSegment>> LoadSegmentsAsync()
    {
        var files = new List<string>();
        if (Directory.Exists(RawImportsDirectory))
        {
            files.AddRange(Directory.EnumerateFiles(RawImportsDirectory, "*.bin"));
        }

        if (Directory.Exists(LiveSegmentsDirectory))
        {
            files.AddRange(Directory.EnumerateFiles(LiveSegmentsDirectory, "*.json"));
        }

        var segments = new List<LoadedSegment>();
        foreach (var file in files.OrderByDescending(File.GetLastWriteTimeUtc))
        {
            var segment = await LoadSegmentAsync(file);
            if (segment is not null)
            {
                segments.Add(segment);
            }
        }

        return segments
            .OrderByDescending(segment => segment.Info.ReceivedAt)
            .ToList();
    }

    private static async Task<LoadedSegment?> LoadSegmentAsync(string file)
    {
        try
        {
            RecordedPage page;
            string id;
            DateTimeOffset receivedAt;
            if (Path.GetExtension(file).Equals(".json", StringComparison.OrdinalIgnoreCase))
            {
                var live = await LiveSegmentSerializer.LoadAsync(file);
                page = new RecordedPage { FileVersion = 0 };
                page.Points.AddRange(live.Points);
                page.StrokeCount = live.Points.Count(point => point.Phase == RecordedPointPhase.Begin);
                page.StartTimestampMilliseconds = live.Points.Count == 0 ? 0 : live.Points.Min(point => point.TimestampMilliseconds);
                page.EndTimestampMilliseconds = live.Points.Count == 0 ? 0 : live.Points.Max(point => point.TimestampMilliseconds);
                id = live.Id;
                receivedAt = live.CreatedAt;
            }
            else
            {
                var raw = await File.ReadAllBytesAsync(file);
                page = await Task.Run(() => RecordedFileDecoder.Decode(raw, 0));
                id = Path.GetFileNameWithoutExtension(file);
                receivedAt = new DateTimeOffset(File.GetLastWriteTimeUtc(file));
            }

            var info = new ImportSegment(
                id,
                file,
                receivedAt,
                page.Points.Count,
                page.StrokeCount,
                page.StartTimestampMilliseconds,
                page.EndTimestampMilliseconds);
            return new LoadedSegment(info, page);
        }
        catch
        {
            return null;
        }
    }
}



