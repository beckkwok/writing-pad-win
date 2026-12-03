using WritingPad.Core.Editing;
using WritingPad.Core.Export;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Export;

public sealed class SvgExporterTests
{
    [Fact]
    public void Export_WritesOnePathPerStroke()
    {
        var strokes = new List<EditableStroke>
        {
            new(
            [
                new RecordedPoint(1, 2, 1, RecordedPointPhase.Begin, 0),
                new RecordedPoint(3, 4, 1, RecordedPointPhase.End, 5)
            ]),
            new(
            [
                new RecordedPoint(5, 6, 1, RecordedPointPhase.Begin, 10),
                new RecordedPoint(7, 8, 1, RecordedPointPhase.End, 15)
            ])
        };

        var svg = SvgExporter.Export(strokes);

        Assert.Contains("width=\"21600\"", svg);
        Assert.Contains("height=\"29700\"", svg);
        Assert.Contains("<path d=\"M21598 1 L21596 3\"/>", svg);
        Assert.Equal(2, CountOccurrences(svg, "<path "));
    }

    [Fact]
    public void Export_SkipsHoverPoints()
    {
        var strokes = new List<EditableStroke>
        {
            new(
            [
                new RecordedPoint(1, 2, 0, RecordedPointPhase.Hover, 0),
                new RecordedPoint(3, 4, 1, RecordedPointPhase.Begin, 5),
                new RecordedPoint(5, 6, 1, RecordedPointPhase.End, 10)
            ])
        };

        var svg = SvgExporter.Export(strokes);

        Assert.Contains("<path d=\"M21596 3 L21594 5\"/>", svg);
        Assert.DoesNotContain("21599", svg);
    }

    private static int CountOccurrences(string value, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = value.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }
}
