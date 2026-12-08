using System.Text.Json;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Pages;

public sealed record ImportSegment(
    string Id,
    string RawPath,
    DateTimeOffset ReceivedAt,
    int PointCount,
    int StrokeCount,
    long StartTimestampMilliseconds,
    long EndTimestampMilliseconds);

public sealed record PageDefinition(
    string Id,
    List<string> SegmentIds,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public string Title { get; init; } = string.Empty;

    public List<string> Tags { get; init; } = [];
}

public sealed class PageStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public int SchemaVersion { get; init; } = StorageSchema.CurrentVersion;

    public List<PageDefinition> Pages { get; init; } = [];

    public PageDefinition? FindPageForSegment(string segmentId)
    {
        return Pages.FirstOrDefault(page => page.SegmentIds.Contains(segmentId));
    }

    public PageDefinition CreatePage(string segmentId, DateTimeOffset now)
    {
        var page = new PageDefinition(
            Guid.NewGuid().ToString("N"),
            [segmentId],
            now,
            now);
        Pages.Add(page);
        return page;
    }

    public PageDefinition UpdateMetadata(
        PageDefinition page,
        string title,
        IEnumerable<string> tags,
        DateTimeOffset now)
    {
        var updated = page with
        {
            Title = title.Trim(),
            Tags = tags
                .Select(tag => tag.Trim())
                .Where(tag => tag.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(tag => tag, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            UpdatedAt = now
        };

        var index = Pages.FindIndex(candidate => candidate.Id == page.Id);
        if (index >= 0)
        {
            Pages[index] = updated;
        }

        return updated;
    }

    public bool DeletePage(string pageId)
    {
        return Pages.RemoveAll(page => page.Id == pageId) > 0;
    }

    public PageDefinition DuplicatePage(PageDefinition source, DateTimeOffset now)
    {
        var copy = new PageDefinition(
            Guid.NewGuid().ToString("N"),
            [.. source.SegmentIds],
            now,
            now)
        {
            Title = string.IsNullOrWhiteSpace(source.Title)
                ? string.Empty
                : $"{source.Title} copy",
            Tags = [.. source.Tags]
        };
        Pages.Add(copy);
        return copy;
    }

    public PageDefinition? ReplaceSegments(
        string pageId,
        IEnumerable<string> segmentIds,
        DateTimeOffset now)
    {
        var index = Pages.FindIndex(page => page.Id == pageId);
        if (index < 0)
        {
            return null;
        }

        var updated = Pages[index] with
        {
            SegmentIds = segmentIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList(),
            UpdatedAt = now
        };
        Pages[index] = updated;
        return updated;
    }

    public PageDefinition MergePages(IEnumerable<PageDefinition> pages, DateTimeOffset now)
    {
        var sources = pages.ToList();
        var segmentIds = sources
            .SelectMany(page => page.SegmentIds)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var tags = sources
            .SelectMany(page => page.Tags)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(tag => tag, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var merged = new PageDefinition(
            Guid.NewGuid().ToString("N"),
            segmentIds,
            now,
            now)
        {
            Title = "Merged page",
            Tags = tags
        };
        Pages.Add(merged);
        return merged;
    }

    public PageDefinition MergeIntoPage(PageDefinition page, string segmentId, DateTimeOffset now)
    {
        if (!page.SegmentIds.Contains(segmentId))
        {
            page.SegmentIds.Add(segmentId);
        }

        var updated = page with { UpdatedAt = now };
        var index = Pages.FindIndex(candidate => candidate.Id == page.Id);
        if (index >= 0)
        {
            Pages[index] = updated;
        }
        else
        {
            Pages.Add(updated);
        }

        return updated;
    }

    public static async Task<PageStore> LoadAsync(string path)
    {
        if (!File.Exists(path))
        {
            return new PageStore();
        }

        await using var stream = File.OpenRead(path);
        var store = await JsonSerializer.DeserializeAsync<PageStore>(stream, JsonOptions)
            ?? new PageStore();
        if (store.SchemaVersion > StorageSchema.CurrentVersion)
        {
            throw new InvalidDataException(
                $"Page store schema {store.SchemaVersion} is newer than supported version " +
                $"{StorageSchema.CurrentVersion}.");
        }

        return store;
    }

    public async Task SaveAsync(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, this, JsonOptions);
    }
}





