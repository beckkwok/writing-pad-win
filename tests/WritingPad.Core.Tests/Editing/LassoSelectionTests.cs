using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class LassoSelectionTests
{
    private static readonly IReadOnlyList<SelectionPoint> Square =
    [
        new(0, 0),
        new(10, 0),
        new(10, 10),
        new(0, 10)
    ];

    [Fact]
    public void IsPointInPolygon_HandlesInsideAndOutside()
    {
        Assert.True(LassoSelection.IsPointInPolygon(new SelectionPoint(5, 5), Square));
        Assert.False(LassoSelection.IsPointInPolygon(new SelectionPoint(15, 5), Square));
        Assert.False(LassoSelection.IsPointInPolygon(new SelectionPoint(5, 15), Square));
    }

    [Fact]
    public void SelectByPolygon_SelectsStrokesWithPointInside()
    {
        var strokes = new List<EditableStroke>
        {
            Stroke(5, 5),
            Stroke(50, 50)
        };

        var selected = LassoSelection.SelectByPolygon(
            strokes,
            Square,
            point => new SelectionPoint(point.X, point.Y));

        Assert.Equal(new[] { 0 }, selected);
    }

    [Fact]
    public void SelectByPolygon_DegeneratePolygonSelectsNothing()
    {
        var strokes = new List<EditableStroke> { Stroke(1, 1) };

        var selected = LassoSelection.SelectByPolygon(
            strokes,
            [new SelectionPoint(1, 1)],
            point => new SelectionPoint(point.X, point.Y));

        Assert.Empty(selected);
    }

    private static EditableStroke Stroke(ushort x, ushort y)
    {
        return new EditableStroke(
        [
            new RecordedPoint(x, y, 1, RecordedPointPhase.Begin, 0),
            new RecordedPoint((ushort)(x + 1), (ushort)(y + 1), 1, RecordedPointPhase.End, 1)
        ]);
    }
}

