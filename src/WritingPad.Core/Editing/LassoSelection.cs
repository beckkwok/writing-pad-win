using WritingPad.Core.Recorded;

namespace WritingPad.Core.Editing;

public readonly record struct SelectionPoint(double X, double Y);

public static class LassoSelection
{
    public static bool IsPointInPolygon(
        SelectionPoint point,
        IReadOnlyList<SelectionPoint> polygon)
    {
        if (polygon.Count < 3)
        {
            return false;
        }

        var inside = false;
        for (var i = 0; i < polygon.Count; i++)
        {
            var j = (i + polygon.Count - 1) % polygon.Count;
            var current = polygon[i];
            var previous = polygon[j];
            var crosses = (current.Y > point.Y) != (previous.Y > point.Y)
                && point.X < ((previous.X - current.X) * (point.Y - current.Y)
                    / (previous.Y - current.Y)) + current.X;
            if (crosses)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    public static IReadOnlyList<int> SelectByPolygon(
        IReadOnlyList<EditableStroke> strokes,
        IReadOnlyList<SelectionPoint> polygon,
        Func<RecordedPoint, SelectionPoint> map)
    {
        if (polygon.Count < 3)
        {
            return [];
        }

        var selected = new List<int>();
        for (var i = 0; i < strokes.Count; i++)
        {
            if (strokes[i].Points.Any(point => IsPointInPolygon(map(point), polygon)))
            {
                selected.Add(i);
            }
        }

        return selected;
    }
}
