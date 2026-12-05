using WritingPad.Core.Pages;

namespace WritingPad.Core.Tests.Pages;

public sealed class PageIndexTests
{
    [Fact]
    public void Build_IndexesPagesSegmentsAndTags()
    {
        var first = CreatePage(
            "page-1",
            "First",
            ["work", "ideas"],
            ["segment-a", "segment-b"]);
        var second = CreatePage(
            "page-2",
            "Second",
            ["WORK"],
            ["segment-c", "segment-a"]);
        var index = PageIndex.Build([first, second]);

        Assert.Same(first, index.FindById("page-1"));
        Assert.Same(second, index.FindById("page-2"));
        Assert.Same(first, index.FindBySegment("segment-a"));
        Assert.Same(second, index.FindBySegment("segment-c"));
        Assert.Equal(2, index.TagCounts["work"]);
        Assert.Equal(1, index.TagCounts["ideas"]);
    }

    [Fact]
    public void FindByTag_IsCaseInsensitiveAndPreservesPageOrder()
    {
        var first = CreatePage("page-1", "First", ["Work"], ["segment-a"]);
        var second = CreatePage("page-2", "Second", ["work"], ["segment-b"]);
        var index = PageIndex.Build([first, second]);

        var matches = index.FindByTag("WORK");

        Assert.Equal(new[] { "page-1", "page-2" }, matches.Select(page => page.Id));
    }

    [Fact]
    public void Search_MatchesTitleAndTags()
    {
        var first = CreatePage("page-1", "Meeting notes", ["work"], ["segment-a"]);
        var second = CreatePage("page-2", "Shopping", ["ideas"], ["segment-b"]);
        var index = PageIndex.Build([first, second]);

        Assert.Equal(new[] { "page-1" }, index.Search("meeting").Select(page => page.Id));
        Assert.Equal(new[] { "page-2" }, index.Search("ideas").Select(page => page.Id));
        Assert.Equal(new[] { "page-1", "page-2" }, index.Search("").Select(page => page.Id));
    }

    private static PageDefinition CreatePage(
        string id,
        string title,
        List<string> tags,
        List<string> segmentIds)
    {
        return new PageDefinition(
            id,
            segmentIds,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow)
        {
            Title = title,
            Tags = tags
        };
    }
}
