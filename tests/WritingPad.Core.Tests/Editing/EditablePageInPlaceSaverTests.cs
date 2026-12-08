using WritingPad.Core.Editing;
using WritingPad.Core.Live;
using WritingPad.Core.Pages;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class EditablePageInPlaceSaverTests
{
    [Fact]
    public async Task SaveAsync_PreservesPageIdAndMetadataAndReplacesSegment()
    {
        var root = Path.Combine(Path.GetTempPath(), $"writingpad-inplace-{Guid.NewGuid():N}");
        var segments = Path.Combine(root, "live-segments");
        var editable = Path.Combine(root, "editable-pages");
        var pagesPath = Path.Combine(root, "pages.json");
        try
        {
            var store = new PageStore();
            var page = store.CreatePage("old-segment", DateTimeOffset.UtcNow);
            page = store.UpdateMetadata(page, "Notes", ["work"], DateTimeOffset.UtcNow);
            var document = EditablePageFactory.FromPages(page.Id, [CreateRecordedPage()]);

            var saved = await EditablePageInPlaceSaver.SaveAsync(
                document,
                store,
                segments,
                editable,
                pagesPath,
                DateTimeOffset.UtcNow.AddSeconds(1));

            Assert.Equal(page.Id, saved.Id);
            Assert.Equal("Notes", saved.Title);
            Assert.Equal(new[] { "work" }, saved.Tags);
            Assert.Single(saved.SegmentIds);
            Assert.NotEqual("old-segment", saved.SegmentIds[0]);
            Assert.True(File.Exists(Path.Combine(segments, $"{saved.SegmentIds[0]}.json")));
            Assert.True(File.Exists(Path.Combine(editable, $"{page.Id}.json")));

            var loadedSegment = await LiveSegmentSerializer.LoadAsync(
                Path.Combine(segments, $"{saved.SegmentIds[0]}.json"));
            Assert.Equal(2, loadedSegment.Points.Count);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task SaveAsync_RejectsMissingPage()
    {
        var root = Path.Combine(Path.GetTempPath(), $"writingpad-inplace-{Guid.NewGuid():N}");
        try
        {
            var document = EditablePageFactory.FromPages("missing", [CreateRecordedPage()]);
            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => EditablePageInPlaceSaver.SaveAsync(
                    document,
                    new PageStore(),
                    Path.Combine(root, "segments"),
                    Path.Combine(root, "editable"),
                    Path.Combine(root, "pages.json"),
                    DateTimeOffset.UtcNow));

            Assert.False(Directory.Exists(Path.Combine(root, "segments")));
            Assert.False(Directory.Exists(Path.Combine(root, "editable")));
            Assert.False(File.Exists(Path.Combine(root, "pages.json")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task SaveAsync_UsesPageScopedSegmentIds()
    {
        var root = Path.Combine(Path.GetTempPath(), $"writingpad-inplace-{Guid.NewGuid():N}");
        try
        {
            var store = new PageStore();
            var first = store.CreatePage("old-a", DateTimeOffset.UtcNow);
            var second = store.CreatePage("old-b", DateTimeOffset.UtcNow);
            var firstDocument = EditablePageFactory.FromPages(first.Id, [CreateRecordedPage()]);
            var secondDocument = EditablePageFactory.FromPages(second.Id, [CreateRecordedPage()]);

            var savedFirst = await EditablePageInPlaceSaver.SaveAsync(
                firstDocument,
                store,
                Path.Combine(root, "segments"),
                Path.Combine(root, "editable"),
                Path.Combine(root, "pages.json"),
                DateTimeOffset.UtcNow);
            var savedSecond = await EditablePageInPlaceSaver.SaveAsync(
                secondDocument,
                store,
                Path.Combine(root, "segments"),
                Path.Combine(root, "editable"),
                Path.Combine(root, "pages.json"),
                DateTimeOffset.UtcNow);

            Assert.NotEqual(savedFirst.SegmentIds[0], savedSecond.SegmentIds[0]);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static RecordedPage CreateRecordedPage()
    {
        var page = new RecordedPage { FileVersion = 0 };
        page.Points.AddRange(
        [
            new RecordedPoint(1, 0, 1, RecordedPointPhase.Begin, 0),
            new RecordedPoint(2, 0, 1, RecordedPointPhase.End, 1)
        ]);
        return page;
    }
}


