using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class PointOperationsTests
{
    [Fact]
    public void FindNearest_ReturnsClosestVisiblePoint()
    {
        var document = Document();

        var hit = PointOperations.FindNearest(
            document,
            new SelectionPoint(11, 0),
            point => new SelectionPoint(point.X, point.Y),
            maxDistance: 5);

        Assert.NotNull(hit);
        Assert.Equal("stroke-1", hit.StrokeId);
        Assert.Equal(1, hit.PointIndex);
    }

    [Fact]
    public void MoveDeleteAndInsert_UpdateStrokeAnchors()
    {
        var document = Document();

        Assert.True(PointOperations.MovePoint(
            document,
            "stroke-1",
            1,
            new RecordedPoint(20, 0, 5, RecordedPointPhase.Move, 2)));
        Assert.Equal(20, document.Layers[0].Strokes[0].Points[1].X);

        Assert.True(PointOperations.DeletePoint(document, "stroke-1", 1));
        Assert.Equal(2, document.Layers[0].Strokes[0].Points.Count);
        Assert.Equal(RecordedPointPhase.Begin, document.Layers[0].Strokes[0].Points[0].Phase);
        Assert.Equal(RecordedPointPhase.End, document.Layers[0].Strokes[0].Points[^1].Phase);

        Assert.True(PointOperations.InsertPoint(
            document,
            "stroke-1",
            1,
            new RecordedPoint(15, 0, 1, RecordedPointPhase.Move, 1)));
        Assert.Equal(3, document.Layers[0].Strokes[0].Points.Count);
        Assert.Equal(RecordedPointPhase.Move, document.Layers[0].Strokes[0].Points[1].Phase);
    }

    [Fact]
    public void DeletePoint_RemovesStrokeWhenTooShort()
    {
        var document = Document();
        Assert.True(PointOperations.DeletePoint(document, "stroke-1", 0));
        Assert.True(PointOperations.DeletePoint(document, document.Layers[0].Strokes[0].Id, 0));
        Assert.Empty(document.Layers[0].Strokes);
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
                    [
                        new EditableStrokeRecord(
                            "stroke-1",
                            [
                                new RecordedPoint(10, 0, 1, RecordedPointPhase.Begin, 0),
                                new RecordedPoint(11, 0, 1, RecordedPointPhase.Move, 1),
                                new RecordedPoint(12, 0, 1, RecordedPointPhase.End, 2)
                            ])
                    ])
            ]
        };
    }
}

