using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class LayerOperationsTests
{
    [Fact]
    public void AddDeleteMoveAndNormalize()
    {
        var document = Document(Layer("a", 0), Layer("b", 1));

        var added = LayerOperations.AddLayer(document, "c");
        Assert.Equal(2, added.SortOrder);

        Assert.True(LayerOperations.MoveLayer(document, added.Id, -2));
        Assert.Equal(added.Id, document.Layers[0].Id);

        Assert.True(LayerOperations.DeleteLayer(document, added.Id));
        Assert.Equal(new[] { 0, 1 }, document.Layers.Select(layer => layer.SortOrder));
    }

    [Fact]
    public void MergeWithPrevious_AppendsStrokes()
    {
        var document = Document(
            Layer("a", 0, Stroke(1)),
            Layer("b", 1, Stroke(2)));

        Assert.True(LayerOperations.MergeWithPrevious(document, document.Layers[1].Id));
        Assert.Single(document.Layers);
        Assert.Equal(2, document.Layers[0].Strokes.Count);
    }

    [Fact]
    public void SplitLayer_MovesTailStrokesToNewLayer()
    {
        var document = Document(Layer("a", 0, Stroke(1), Stroke(2), Stroke(3)));

        Assert.True(LayerOperations.SplitLayer(document, document.Layers[0].Id, 2));
        Assert.Equal(2, document.Layers.Count);
        Assert.Equal(2, document.Layers[0].Strokes.Count);
        Assert.Single(document.Layers[1].Strokes);
    }

    [Fact]
    public void CopyAndPaste_CreatesIndependentIds()
    {
        var document = Document(Layer("a", 0, Stroke(1)));
        var copy = LayerOperations.CloneLayer(document.Layers[0]);
        var pasted = LayerOperations.PasteLayer(document, copy);

        Assert.NotEqual(document.Layers[0].Id, pasted.Id);
        Assert.NotEqual(
            document.Layers[0].Strokes[0].Id,
            pasted.Strokes[0].Id);
        Assert.Equal(2, document.Layers.Count);
    }

    [Fact]
    public void ToggleVisibility_ExcludesHiddenLayerFromFlatten()
    {
        var document = Document(Layer("a", 0, Stroke(1)));

        Assert.True(LayerOperations.ToggleVisibility(document, document.Layers[0].Id));
        Assert.Empty(document.FlattenPoints());
    }

    private static EditablePageDocument Document(params EditableLayerRecord[] layers)
    {
        return new EditablePageDocument("page-1") { Layers = [.. layers] };
    }

    private static EditableLayerRecord Layer(
        string name,
        int order,
        params EditableStrokeRecord[] strokes)
    {
        return new EditableLayerRecord(
            Guid.NewGuid().ToString("N"),
            name,
            order,
            [.. strokes]);
    }

    private static EditableStrokeRecord Stroke(ushort x)
    {
        return new EditableStrokeRecord(
            Guid.NewGuid().ToString("N"),
            [
                new RecordedPoint(x, 0, 1, RecordedPointPhase.Begin, 0),
                new RecordedPoint((ushort)(x + 1), 0, 1, RecordedPointPhase.End, 1)
            ]);
    }
}

