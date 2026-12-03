using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Editing;

public sealed class StrokeExtractorTests
{
    [Fact]
    public void Extract_GroupsPointsByBeginAndEnd()
    {
        var page = new RecordedPage { FileVersion = 0 };
        page.Points.AddRange(
        [
            new RecordedPoint(1, 1, 1, RecordedPointPhase.Begin, 5),
            new RecordedPoint(2, 2, 1, RecordedPointPhase.Move, 10),
            new RecordedPoint(3, 3, 1, RecordedPointPhase.End, 15),
            new RecordedPoint(4, 4, 1, RecordedPointPhase.Begin, 20),
            new RecordedPoint(5, 5, 1, RecordedPointPhase.End, 25)
        ]);

        var strokes = StrokeExtractor.Extract([page]);

        Assert.Equal(2, strokes.Count);
        Assert.Equal(3, strokes[0].Points.Count);
        Assert.Equal(2, strokes[1].Points.Count);
    }

    [Fact]
    public void Extract_FlushesUnterminatedStroke()
    {
        var page = new RecordedPage { FileVersion = 0 };
        page.Points.AddRange(
        [
            new RecordedPoint(1, 1, 1, RecordedPointPhase.Begin, 5),
            new RecordedPoint(2, 2, 1, RecordedPointPhase.Move, 10)
        ]);

        var strokes = StrokeExtractor.Extract([page]);

        Assert.Single(strokes);
        Assert.Equal(2, strokes[0].Points.Count);
    }
}
