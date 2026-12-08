using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class SelectionOperationsTests
{
    [Fact]
    public void CopyDeleteAndPaste_UseIndependentStrokes()
    {
        var document = Document();
        var original = document.Layers[0].Strokes[0];

        var clipboard = SelectionOperations.Copy(document, [original.Id]);
        var pasted = SelectionOperations.Paste(document, document.Layers[0].Id, clipboard);

        Assert.Single(clipboard);
        Assert.Equal(original.Id, clipboard[0].Id);
        Assert.NotEqual(original.Id, pasted[0].Id);
        Assert.Equal(2, document.Layers[0].Strokes.Count);

        Assert.Equal(1, SelectionOperations.Delete(document, [original.Id]));
        Assert.Single(document.Layers[0].Strokes);
        Assert.Equal(pasted[0].Id, document.Layers[0].Strokes[0].Id);
    }

    [Fact]
    public void Transform_MovesSelectedPointsOnly()
    {
        var document = Document();
        var first = document.Layers[0].Strokes[0];
        var second = document.Layers[1].Strokes[0];

        var changed = SelectionOperations.Transform(
            document,
            [first.Id],
            point => point with { X = (ushort)(point.X + 10) });

        Assert.Equal(1, changed);
        Assert.Equal(11, document.Layers[0].Strokes[0].Points[0].X);
        Assert.Equal(2, document.Layers[1].Strokes[0].Points[0].X);
        Assert.Equal(second.Id, document.Layers[1].Strokes[0].Id);
    }

    [Fact]
    public void Paste_RejectsMissingLayer()
    {
        var document = Document();
        var clipboard = SelectionOperations.Copy(document, [document.Layers[0].Strokes[0].Id]);

        Assert.Throws<KeyNotFoundException>(
            () => SelectionOperations.Paste(document, "missing", clipboard));
    }

    private static EditablePageDocument Document()
    {
        return new EditablePageDocument("page-1")
        {
            Layers =
            [
                new EditableLayerRecord(
                    "layer-1",
                    "Layer 1",
                    0,
                    [Stroke("stroke-1", 1)]),
                new EditableLayerRecord(
                    "layer-2",
                    "Layer 2",
                    1,
                    [Stroke("stroke-2", 2)])
            ]
        };
    }

    private static EditableStrokeRecord Stroke(string id, ushort x)
    {
        return new EditableStrokeRecord(
            id,
            [
                new RecordedPoint(x, 0, 1, RecordedPointPhase.Begin, 0),
                new RecordedPoint((ushort)(x + 1), 0, 1, RecordedPointPhase.End, 1)
            ]);
    }
}
