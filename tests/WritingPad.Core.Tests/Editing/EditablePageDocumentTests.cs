using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class EditablePageDocumentTests
{
    [Fact]
    public void Factory_CreatesLayerPerSourcePage()
    {
        var first = Page(1);
        var second = Page(2);

        var document = EditablePageFactory.FromPages("page-1", [first, second]);

        Assert.Equal(2, document.Layers.Count);
        Assert.Equal(new[] { "Layer 1", "Layer 2" }, document.Layers.Select(layer => layer.Name));
        Assert.All(document.Layers, layer => Assert.Single(layer.Strokes));
    }

    [Fact]
    public void FlattenPoints_PreservesLayerOrder()
    {
        var document = EditablePageFactory.FromPages("page-1", [Page(1), Page(2)]);

        var points = document.FlattenPoints().ToList();

        Assert.Equal(new ushort[] { 1, 2, 2, 3 }, points.Select(point => point.X));
    }

    [Fact]
    public void DeepClone_CopiesTextsAndStrokePoints()
    {
        var document = EditablePageFactory.FromPages("page-1", [Page(1)]) with
        {
            Texts =
            [
                new EditableTextRecord("t1", "hello", 10, 20, 800, "Segoe UI", "#FF000000")
            ]
        };

        var clone = document.DeepClone();
        clone.Texts.Add(new EditableTextRecord("t2", "world", 30, 40, 800, "Segoe UI", "#FF000000"));
        clone.Layers[0].Strokes[0].Points.Add(new RecordedPoint(9, 9, 1, RecordedPointPhase.Move, 9));

        Assert.Single(document.Texts);
        Assert.Equal(2, clone.Texts.Count);
        Assert.Equal(2, document.Layers[0].Strokes[0].Points.Count);
        Assert.Equal(3, clone.Layers[0].Strokes[0].Points.Count);
    }

    [Fact]
    public async Task Store_RoundTripsDocument()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-editable-{Guid.NewGuid():N}.json");
        var document = EditablePageFactory.FromPages("page-1", [Page(1)]);

        await EditablePageStore.SaveAsync(path, document);
        var loaded = await EditablePageStore.LoadAsync(path);

        Assert.NotNull(loaded);
        Assert.Equal(1, loaded.SchemaVersion);
        Assert.Equal("page-1", loaded.PageId);
        Assert.Single(loaded.Layers);
        File.Delete(path);
    }

    [Fact]
    public async Task CopyForPageAsync_CopiesEditableContentWithNewPageId()
    {
        var sourcePath = Path.Combine(Path.GetTempPath(), $"writingpad-source-{Guid.NewGuid():N}.json");
        var destinationPath = Path.Combine(Path.GetTempPath(), $"writingpad-copy-{Guid.NewGuid():N}.json");
        var source = EditablePageFactory.FromPages("page-source", [Page(1)]) with
        {
            Texts =
            [
                new EditableTextRecord("text-1", "hello", 10, 20, 1200, "Segoe UI", "#FF000000")
                {
                    IsBold = true,
                    IsItalic = true
                }
            ]
        };
        await EditablePageStore.SaveAsync(sourcePath, source);

        var copied = await EditablePageStore.CopyForPageAsync(sourcePath, destinationPath, "page-copy");
        var loaded = await EditablePageStore.LoadAsync(destinationPath);
        var original = await EditablePageStore.LoadAsync(sourcePath);

        Assert.True(copied);
        Assert.NotNull(loaded);
        Assert.Equal("page-copy", loaded.PageId);
        var copiedText = Assert.Single(loaded.Texts);
        Assert.Equal("hello", copiedText.Text);
        Assert.True(copiedText.IsBold);
        Assert.True(copiedText.IsItalic);
        Assert.Single(loaded.Layers);
        Assert.Equal("page-source", original!.PageId);
        Assert.Equal("hello", Assert.Single(original.Texts).Text);
        File.Delete(sourcePath);
        File.Delete(destinationPath);
    }

    [Fact]
    public async Task Store_RoundTripsBoldAndItalicFormatting()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-format-{Guid.NewGuid():N}.json");
        var document = EditablePageFactory.FromPages("page-1", [Page(1)]) with
        {
            Texts =
            [
                new EditableTextRecord("t1", "formatted", 10, 20, 1600, "Segoe UI", "#FF18488C")
                {
                    IsBold = true,
                    IsItalic = true
                }
            ]
        };

        await EditablePageStore.SaveAsync(path, document);
        var loaded = await EditablePageStore.LoadAsync(path);

        Assert.NotNull(loaded);
        var text = Assert.Single(loaded.Texts);
        Assert.True(text.IsBold);
        Assert.True(text.IsItalic);
        File.Delete(path);
    }

    [Fact]
    public async Task Store_OldTextJsonDefaultsBoldAndItalicToFalse()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-legacy-text-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(
            path,
            """
            {
              "SchemaVersion": 1,
              "PageId": "page-old",
              "Layers": [],
              "Texts": [
                {
                  "Id": "t1",
                  "Text": "legacy",
                  "X": 10,
                  "Y": 20,
                  "FontSize": 1200,
                  "FontFamily": "Segoe UI",
                  "Color": "#FF000000"
                }
              ]
            }
            """);

        var loaded = await EditablePageStore.LoadAsync(path);

        Assert.NotNull(loaded);
        var text = Assert.Single(loaded.Texts);
        Assert.False(text.IsBold);
        Assert.False(text.IsItalic);
        File.Delete(path);
    }
    [Fact]
    public async Task CopyForPageAsync_MissingSourceReturnsFalse()
    {
        var sourcePath = Path.Combine(Path.GetTempPath(), $"writingpad-missing-source-{Guid.NewGuid():N}.json");
        var destinationPath = Path.Combine(Path.GetTempPath(), $"writingpad-copy-{Guid.NewGuid():N}.json");

        var copied = await EditablePageStore.CopyForPageAsync(sourcePath, destinationPath, "page-copy");

        Assert.False(copied);
        Assert.False(File.Exists(destinationPath));
    }
    [Fact]
    public async Task Store_MissingFileReturnsNull()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-missing-{Guid.NewGuid():N}.json");

        Assert.Null(await EditablePageStore.LoadAsync(path));
    }

    [Fact]
    public async Task Store_RejectsNewerSchemaVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-future-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(
            path,
            """
            {
              "SchemaVersion": 2,
              "PageId": "page-1",
              "Layers": []
            }
            """);

        await Assert.ThrowsAsync<InvalidDataException>(() => EditablePageStore.LoadAsync(path));
        File.Delete(path);
    }

    private static RecordedPage Page(ushort x)
    {
        var page = new RecordedPage { FileVersion = 0 };
        page.Points.AddRange(
        [
            new RecordedPoint(x, 0, 1, RecordedPointPhase.Begin, 0),
            new RecordedPoint((ushort)(x + 1), 0, 1, RecordedPointPhase.End, 1)
        ]);
        return page;
    }
}
