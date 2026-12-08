using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class StrokeEraserTests
{
    [Fact]
    public void Erase_RemovesFullyCoveredStroke()
    {
        var document = Document(Stroke(1, 2, 3, 4));

        var result = StrokeEraser.Erase(
            document,
            [new SelectionPoint(2.5, 0)],
            radius: 10,
            point => new SelectionPoint(point.X, point.Y));

        Assert.Equal(1, result.RemovedStrokes);
        Assert.Empty(document.Layers[0].Strokes);
    }

    [Fact]
    public void Erase_SplitsPartiallyCoveredStroke()
    {
        var document = Document(Stroke(1, 2, 3, 4, 5, 6));

        var result = StrokeEraser.Erase(
            document,
            [new SelectionPoint(3.5, 0)],
            radius: 1.1,
            point => new SelectionPoint(point.X, point.Y));

        Assert.Equal(1, result.SplitStrokes);
        Assert.Equal(2, document.Layers[0].Strokes.Count);
        Assert.All(document.Layers[0].Strokes, stroke =>
        {
            Assert.Equal(RecordedPointPhase.Begin, stroke.Points[0].Phase);
            Assert.Equal(RecordedPointPhase.End, stroke.Points[^1].Phase);
        });
    }

    [Fact]
    public void Erase_LeavesUnrelatedStrokesUntouched()
    {
        var document = Document(Stroke(100, 101, 102));

        var result = StrokeEraser.Erase(
            document,
            [new SelectionPoint(0, 0)],
            radius: 10,
            point => new SelectionPoint(point.X, point.Y));

        Assert.Equal(0, result.RemovedStrokes);
        Assert.Equal(0, result.SplitStrokes);
        Assert.Single(document.Layers[0].Strokes);
        Assert.Equal("stroke-1", document.Layers[0].Strokes[0].Id);
    }

    private static EditablePageDocument Document(params EditableStrokeRecord[] strokes)
    {
        var layer = new EditableLayerRecord("layer-1", "Layer 1", 0, [.. strokes]);
        return new EditablePageDocument("page-1") { Layers = [layer] };
    }

    private static EditableStrokeRecord Stroke(params ushort[] xs)
    {
        var points = xs
            .Select((x, index) => new RecordedPoint(
                x,
                0,
                1,
                index == 0
                    ? RecordedPointPhase.Begin
                    : index == xs.Length - 1
                        ? RecordedPointPhase.End
                        : RecordedPointPhase.Move,
                index))
            .ToList();
        return new EditableStrokeRecord("stroke-1", points);
    }
}
