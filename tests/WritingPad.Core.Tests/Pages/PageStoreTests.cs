using WritingPad.Core.Pages;

namespace WritingPad.Core.Tests.Pages;

public sealed class PageStoreTests
{
    [Fact]
    public async Task SaveAndLoad_RoundTripsPages()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-pages-{Guid.NewGuid():N}.json");
        var now = DateTimeOffset.UtcNow;
        var store = new PageStore();
        var page = store.CreatePage("segment-a", now);
        store.MergeIntoPage(page, "segment-b", now.AddSeconds(1));

        await store.SaveAsync(path);
        var loaded = await PageStore.LoadAsync(path);

        Assert.Equal(1, loaded.SchemaVersion);
        Assert.Single(loaded.Pages);
        Assert.Equal(new[] { "segment-a", "segment-b" }, loaded.Pages[0].SegmentIds);
        Assert.Equal(page.Id, loaded.Pages[0].Id);
        File.Delete(path);
    }

    [Fact]
    public void MergeIntoPage_PreservesOrderAndIgnoresDuplicate()
    {
        var now = DateTimeOffset.UtcNow;
        var store = new PageStore();
        var page = store.CreatePage("segment-a", now);

        page = store.MergeIntoPage(page, "segment-b", now.AddSeconds(1));
        page = store.MergeIntoPage(page, "segment-b", now.AddSeconds(2));

        Assert.Equal(new[] { "segment-a", "segment-b" }, page.SegmentIds);
        Assert.Equal(now.AddSeconds(2), page.UpdatedAt);
    }

    [Fact]
    public async Task UpdateMetadata_SavesTitleAndTags()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-metadata-{Guid.NewGuid():N}.json");
        var store = new PageStore();
        var page = store.CreatePage("segment-a", DateTimeOffset.UtcNow);

        page = store.UpdateMetadata(page, "Meeting notes", ["work", " work ", "ideas"], DateTimeOffset.UtcNow);
        await store.SaveAsync(path);
        var loaded = await PageStore.LoadAsync(path);

        Assert.Equal("Meeting notes", loaded.Pages[0].Title);
        Assert.Equal(new[] { "ideas", "work" }, loaded.Pages[0].Tags);
        File.Delete(path);
    }

    [Fact]
    public async Task LoadAsync_AllowsMissingMetadataFields()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-old-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(
            path,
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

        var loaded = await PageStore.LoadAsync(path);

        Assert.Equal(1, loaded.SchemaVersion);
        Assert.Equal(string.Empty, loaded.Pages[0].Title);
        Assert.Empty(loaded.Pages[0].Tags);
        File.Delete(path);
    }

    [Fact]
    public async Task Save_WritesSchemaVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-version-{Guid.NewGuid():N}.json");
        var store = new PageStore();
        store.CreatePage("segment-a", DateTimeOffset.UtcNow);

        await store.SaveAsync(path);
        var json = await File.ReadAllTextAsync(path);

        Assert.Contains("\"SchemaVersion\": 1", json);
        File.Delete(path);
    }

    [Fact]
    public async Task LoadAsync_RejectsNewerSchemaVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-future-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(
            path,
            """
            {
              "SchemaVersion": 2,
              "Pages": []
            }
            """);

        await Assert.ThrowsAsync<InvalidDataException>(() => PageStore.LoadAsync(path));
        File.Delete(path);
    }

    [Fact]
    public void DeletePage_RemovesOnlyThatPage()
    {
        var store = new PageStore();
        var page = store.CreatePage("segment-a", DateTimeOffset.UtcNow);

        Assert.True(store.DeletePage(page.Id));
        Assert.Empty(store.Pages);
        Assert.False(store.DeletePage(page.Id));
    }

    [Fact]
    public void DuplicatePage_CopiesSegmentsMetadataAndNewId()
    {
        var store = new PageStore();
        var page = store.CreatePage("segment-a", DateTimeOffset.UtcNow);
        page = store.MergeIntoPage(page, "segment-b", DateTimeOffset.UtcNow);
        page = store.UpdateMetadata(page, "Notes", ["work"], DateTimeOffset.UtcNow);

        var copy = store.DuplicatePage(page, DateTimeOffset.UtcNow.AddSeconds(1));

        Assert.NotEqual(page.Id, copy.Id);
        Assert.Equal(page.SegmentIds, copy.SegmentIds);
        Assert.Equal("Notes copy", copy.Title);
        Assert.Equal(new[] { "work" }, copy.Tags);
        Assert.Equal(2, store.Pages.Count);
    }

    [Fact]
    public void MergePages_CombinesSegmentsAndTagsAndKeepsOriginals()
    {
        var store = new PageStore();
        var first = store.CreatePage("segment-a", DateTimeOffset.UtcNow);
        first = store.MergeIntoPage(first, "segment-b", DateTimeOffset.UtcNow);
        first = store.UpdateMetadata(first, "First", ["work"], DateTimeOffset.UtcNow);
        var second = store.CreatePage("segment-c", DateTimeOffset.UtcNow);
        second = store.MergeIntoPage(second, "segment-a", DateTimeOffset.UtcNow);
        second = store.UpdateMetadata(second, "Second", ["ideas", "work"], DateTimeOffset.UtcNow);

        var merged = store.MergePages([first, second], DateTimeOffset.UtcNow.AddSeconds(1));

        Assert.Equal(new[] { "segment-a", "segment-b", "segment-c" }, merged.SegmentIds);
        Assert.Equal(new[] { "ideas", "work" }, merged.Tags);
        Assert.Equal("Merged page", merged.Title);
        Assert.Equal(3, store.Pages.Count);
        Assert.Contains(store.Pages, page => page.Id == first.Id);
        Assert.Contains(store.Pages, page => page.Id == second.Id);
    }

    [Fact]
    public void FindPageForSegment_ReturnsContainingPage()
    {
        var store = new PageStore();
        var page = store.CreatePage("segment-a", DateTimeOffset.UtcNow);
        store.MergeIntoPage(page, "segment-b", DateTimeOffset.UtcNow);

        Assert.Equal(page.Id, store.FindPageForSegment("segment-a")?.Id);
        Assert.Equal(page.Id, store.FindPageForSegment("segment-b")?.Id);
        Assert.Null(store.FindPageForSegment("segment-c"));
    }
}






