using WritingPad.Core.Editing;
using WritingPad.Core.Recognition;
using WritingPad.Core.Recorded;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Tests.Recognition;

public sealed class RecognitionModelTests
{
    [Fact]
    public async Task Store_RoundTripsTextShapeGeometryReferencesAndEdits()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"writingpad-recognition-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
            var path = RecognitionStore.GetPath(temp, "page-1");
            var result = new RecognitionResult
            {
                PageId = "page-1",
                Source = new RecognitionSourceScope
                {
                    Kind = RecognitionSourceScopeKind.SelectedStrokes,
                    StrokeIds = ["layer-1/stroke-1"],
                    Region = new RecognitionBounds(10, 20, 300, 200)
                },
                SourceRevision = "revision-1",
                Language = "en-US",
                Provider = "InkAnalyzer",
                Status = RecognitionResultStatus.Current,
                CreatedAt = now,
                UpdatedAt = now,
                Blocks =
                [
                    new RecognitionBlock
                    {
                        Id = "block-text",
                        Kind = RecognitionBlockKind.Text,
                        RecognizedText = "hello",
                        Bounds = new RecognitionBounds(100, 200, 400, 80),
                        RotatedPolygon = [new RecognitionPoint(100, 200), new RecognitionPoint(500, 200)],
                        ReadingOrder = 0,
                        SourceStrokeIds = ["layer-1/stroke-1"],
                        Confidence = 0.91,
                        Alternates = ["hello", "hallo"],
                        EditedText = "hello edited"
                    },
                    new RecognitionBlock
                    {
                        Id = "block-shape",
                        Kind = RecognitionBlockKind.Shape,
                        ShapeKind = "Square",
                        Bounds = new RecognitionBounds(600, 700, 500, 500),
                        ReadingOrder = 1,
                        SourceStrokeIds = ["layer-1/stroke-2"]
                    }
                ]
            };

            await RecognitionStore.SaveAsync(path, result);
            var loaded = await RecognitionStore.LoadAsync(path);

            Assert.NotNull(loaded);
            Assert.Equal(StorageSchema.CurrentVersion, loaded!.SchemaVersion);
            Assert.Equal("page-1", loaded.PageId);
            Assert.Equal(RecognitionSourceScopeKind.SelectedStrokes, loaded.Source.Kind);
            Assert.Equal(["layer-1/stroke-1"], loaded.Source.StrokeIds);
            Assert.Equal(new RecognitionBounds(10, 20, 300, 200), loaded.Source.Region);
            Assert.Equal("revision-1", loaded.SourceRevision);
            Assert.Equal("en-US", loaded.Language);
            Assert.Equal("InkAnalyzer", loaded.Provider);
            Assert.Equal(RecognitionResultStatus.Current, loaded.Status);
            Assert.Equal(now, loaded.CreatedAt);
            Assert.Equal(now, loaded.UpdatedAt);

            Assert.Equal(2, loaded.Blocks.Count);
            var text = loaded.Blocks[0];
            Assert.Equal("block-text", text.Id);
            Assert.Equal(RecognitionBlockKind.Text, text.Kind);
            Assert.Equal("hello", text.RecognizedText);
            Assert.Equal("hello edited", text.EditedText);
            Assert.True(text.IsEdited);
            Assert.Equal("hello edited", text.EffectiveText);
            Assert.Equal(new RecognitionBounds(100, 200, 400, 80), text.Bounds);
            Assert.Equal(2, text.RotatedPolygon.Count);
            Assert.Equal(0, text.ReadingOrder);
            Assert.Equal(["layer-1/stroke-1"], text.SourceStrokeIds);
            Assert.Equal(0.91, text.Confidence);
            Assert.Equal(["hello", "hallo"], text.Alternates);

            var shape = loaded.Blocks[1];
            Assert.Equal(RecognitionBlockKind.Shape, shape.Kind);
            Assert.Equal("Square", shape.ShapeKind);
            Assert.Equal(1, shape.ReadingOrder);
            Assert.False(shape.IsEdited);
            Assert.Equal(string.Empty, shape.EffectiveText);
            Assert.Equal(["layer-1/stroke-2"], shape.SourceStrokeIds);
            Assert.StartsWith("page-1", Path.GetFileName(path));
            Assert.Empty(Directory.EnumerateFiles(temp, "*.tmp"));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void SourceRevision_ChangesWhenInkChanges()
    {
        var revision1 = RecognitionSourceRevision.Compute(CreateDocument(10));
        var revision2 = RecognitionSourceRevision.Compute(CreateDocument(11));
        var hiddenRevision = RecognitionSourceRevision.Compute(
            CreateDocument(10) with
            {
                Layers = [CreateDocument(10).Layers[0] with { IsVisible = false }]
            });

        Assert.NotEqual(revision1, revision2);
        Assert.NotEqual(revision1, hiddenRevision);
        Assert.Equal(revision1, RecognitionSourceRevision.Compute(CreateDocument(10)));
    }

    [Fact]
    public void MarkStaleIfInkChanged_MarksStaleAndPreservesEdits()
    {
        var document = CreateDocument(10);
        var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
        var result = new RecognitionResult
        {
            PageId = "page-1",
            SourceRevision = RecognitionSourceRevision.Compute(document),
            Status = RecognitionResultStatus.Current,
            CreatedAt = now,
            UpdatedAt = now,
            Blocks =
            [
                new RecognitionBlock
                {
                    Id = "block-text",
                    RecognizedText = "original",
                    EditedText = "user edit"
                }
            ]
        };

        var unchanged = result.MarkStaleIfInkChanged(document, now.AddMinutes(1));
        Assert.Equal(RecognitionResultStatus.Current, unchanged.Status);
        Assert.Equal(now, unchanged.UpdatedAt);
        Assert.False(result.IsStaleFor(document));

        var changedDocument = CreateDocument(11);
        var later = now.AddMinutes(2);
        var stale = result.MarkStaleIfInkChanged(changedDocument, later);
        Assert.Equal(RecognitionResultStatus.Stale, stale.Status);
        Assert.Equal(later, stale.UpdatedAt);
        Assert.True(stale.IsStaleFor(changedDocument));
        Assert.Equal("user edit", stale.Blocks[0].EditedText);
        Assert.True(stale.Blocks[0].IsEdited);
        Assert.Equal("user edit", stale.Blocks[0].EffectiveText);
    }

    [Fact]
    public void EditedText_CanBeResetToRecognizedText()
    {
        var block = new RecognitionBlock
        {
            RecognizedText = "recognized",
            EditedText = "edited"
        };

        var reset = block.WithEditedText(null);

        Assert.False(reset.IsEdited);
        Assert.Equal("recognized", reset.EffectiveText);
    }

    [Fact]
    public async Task Store_ReturnsNullForMissingAndCorruptMetadata()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"writingpad-recognition-corrupt-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            var missing = RecognitionStore.GetPath(temp, "missing");
            Assert.Null(await RecognitionStore.LoadAsync(missing));

            var corrupt = RecognitionStore.GetPath(temp, "corrupt");
            await File.WriteAllTextAsync(corrupt, "{not-json");
            Assert.Null(await RecognitionStore.LoadAsync(corrupt));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public async Task Store_RejectsFutureSchema()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"writingpad-recognition-schema-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            var path = RecognitionStore.GetPath(temp, "page-1");
            await File.WriteAllTextAsync(path, "{\"SchemaVersion\": 999, \"PageId\": \"page-1\"}");

            await Assert.ThrowsAsync<InvalidDataException>(
                () => RecognitionStore.LoadAsync(path));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static EditablePageDocument CreateDocument(ushort x)
    {
        return new EditablePageDocument("page-1")
        {
            Layers =
            [
                new EditableLayerRecord(
                    "layer-1",
                    "Layer 1",
                    0,
                    [
                        new EditableStrokeRecord(
                            "stroke-1",
                            [
                                new RecordedPoint(x, 20, 500, RecordedPointPhase.Begin, 1000),
                                new RecordedPoint(30, 40, 700, RecordedPointPhase.Move, 1005),
                                new RecordedPoint(50, 60, 800, RecordedPointPhase.End, 1010)
                            ])
                    ])
            ]
        };
    }
}
