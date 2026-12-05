using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class StrokeReplayTests
{
    [Fact]
    public void Next_RevealsStrokesInOrderUntilComplete()
    {
        var strokes = new List<EditableStroke>
        {
            Stroke(1),
            Stroke(2),
            Stroke(3)
        };
        var replay = new StrokeReplay(strokes);

        Assert.True(replay.Next());
        Assert.True(replay.Next());
        Assert.Equal(2, replay.VisibleStrokeCount);
        Assert.Equal([1, 2], replay.VisibleStrokes.Select(FirstX));
        Assert.True(replay.Next());
        Assert.True(replay.IsComplete);
        Assert.False(replay.Next());
    }

    [Fact]
    public void Previous_StepsBackAndStopsAtStart()
    {
        var replay = new StrokeReplay([Stroke(1), Stroke(2)]);
        replay.Next();
        replay.Next();

        Assert.True(replay.Previous());
        Assert.Equal(1, replay.VisibleStrokeCount);
        Assert.True(replay.Previous());
        Assert.False(replay.Previous());
        Assert.Equal(0, replay.VisibleStrokeCount);
    }

    [Fact]
    public void Reset_HidesAllStrokes()
    {
        var replay = new StrokeReplay([Stroke(1), Stroke(2)]);
        replay.Next();
        replay.Next();

        replay.Reset();

        Assert.Equal(0, replay.VisibleStrokeCount);
        Assert.False(replay.IsComplete);
    }

    private static EditableStroke Stroke(int x)
    {
        return new EditableStroke(
        [
            new RecordedPoint((ushort)x, 0, 1, RecordedPointPhase.Begin, 0),
            new RecordedPoint((ushort)(x + 1), 0, 1, RecordedPointPhase.End, 1)
        ]);
    }

    private static int FirstX(EditableStroke stroke)
    {
        return stroke.Points[0].X;
    }
}
