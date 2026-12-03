using WritingPad.Core.Recorded;

namespace WritingPad.Core.Editing;

public sealed record EditableStroke(List<RecordedPoint> Points);

public static class StrokeExtractor
{
    public static List<EditableStroke> Extract(IEnumerable<RecordedPage> pages)
    {
        var strokes = new List<EditableStroke>();
        foreach (var page in pages)
        {
            ExtractPage(page, strokes);
        }

        return strokes;
    }

    private static void ExtractPage(RecordedPage page, List<EditableStroke> strokes)
    {
        var current = new List<RecordedPoint>();
        foreach (var point in page.Points)
        {
            if (point.Phase == RecordedPointPhase.Hover)
            {
                continue;
            }

            if (point.Phase == RecordedPointPhase.Begin && current.Count > 0)
            {
                strokes.Add(new EditableStroke(current));
                current = [];
            }

            current.Add(point);

            if (point.Phase == RecordedPointPhase.End && current.Count > 0)
            {
                strokes.Add(new EditableStroke(current));
                current = [];
            }
        }

        if (current.Count > 0)
        {
            strokes.Add(new EditableStroke(current));
        }
    }
}
