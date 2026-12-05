namespace WritingPad.Core.Pages;

public sealed class PageIndex
{
    private readonly IReadOnlyList<PageDefinition> _pages;
    private readonly IReadOnlyDictionary<string, PageDefinition> _byId;
    private readonly IReadOnlyDictionary<string, PageDefinition> _bySegment;
    private readonly IReadOnlyDictionary<string, int> _tagCounts;

    private PageIndex(
        IReadOnlyList<PageDefinition> pages,
        IReadOnlyDictionary<string, PageDefinition> byId,
        IReadOnlyDictionary<string, PageDefinition> bySegment,
        IReadOnlyDictionary<string, int> tagCounts)
    {
        _pages = pages;
        _byId = byId;
        _bySegment = bySegment;
        _tagCounts = tagCounts;
    }

    public IReadOnlyList<PageDefinition> Pages => _pages;

    public IReadOnlyDictionary<string, int> TagCounts => _tagCounts;

    public static PageIndex Build(IEnumerable<PageDefinition> pages)
    {
        var pageList = pages.ToList();
        var byId = new Dictionary<string, PageDefinition>(StringComparer.Ordinal);
        var bySegment = new Dictionary<string, PageDefinition>(StringComparer.Ordinal);
        var tagCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var page in pageList)
        {
            byId.TryAdd(page.Id, page);
            foreach (var segmentId in page.SegmentIds)
            {
                bySegment.TryAdd(segmentId, page);
            }

            foreach (var tag in page.Tags.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                tagCounts[tag] = tagCounts.GetValueOrDefault(tag) + 1;
            }
        }

        return new PageIndex(pageList, byId, bySegment, tagCounts);
    }

    public PageDefinition? FindById(string pageId)
    {
        return _byId.GetValueOrDefault(pageId);
    }

    public PageDefinition? FindBySegment(string segmentId)
    {
        return _bySegment.GetValueOrDefault(segmentId);
    }

    public IReadOnlyList<PageDefinition> FindByTag(string tag)
    {
        return _pages
            .Where(page => page.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            .ToList();
    }

    public IReadOnlyList<PageDefinition> Search(string query)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
        {
            return _pages;
        }

        return _pages
            .Where(page =>
                page.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || page.Tags.Any(tag => tag.Contains(trimmed, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }
}
