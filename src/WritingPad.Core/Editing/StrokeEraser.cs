using WritingPad.Core.Recorded;

namespace WritingPad.Core.Editing;

public sealed record StrokeEraseResult(int RemovedStrokes, int SplitStrokes);

public static class StrokeEraser
{
    public static StrokeEraseResult Erase(
        EditablePageDocument document,
        IReadOnlyList<SelectionPoint> path,
        double radius,
        Func<RecordedPoint, SelectionPoint> map)
    {
        if (path.Count == 0 || radius <= 0)
        {
            return new StrokeEraseResult(0, 0);
        }

        var removed = 0;
        var split = 0;
        foreach (var layer in document.Layers)
        {
            var updated = new List<EditableStrokeRecord>();
            foreach (var stroke in layer.Strokes)
            {
                var erasedFlags = stroke.Points
                    .Select(point => IsNearPath(map(point), path, radius))
                    .ToList();
                if (!erasedFlags.Any(flag => flag))
                {
                    updated.Add(stroke);
                    continue;
                }

                var runs = BuildRuns(stroke.Points, erasedFlags);
                if (runs.Count == 0)
                {
                    removed++;
                    continue;
                }

                if (runs.Count > 1)
                {
                    split++;
                }

                for (var index = 0; index < runs.Count; index++)
                {
                    updated.Add(new EditableStrokeRecord(
                        index == 0 ? stroke.Id : Guid.NewGuid().ToString("N"),
                        NormalizePhases(runs[index])));
                }
            }

            layer.Strokes.Clear();
            layer.Strokes.AddRange(updated);
        }

        return new StrokeEraseResult(removed, split);
    }

    private static bool IsNearPath(
        SelectionPoint point,
        IReadOnlyList<SelectionPoint> path,
        double radius)
    {
        if (path.Count == 1)
        {
            return Distance(point, path[0]) <= radius;
        }

        for (var i = 1; i < path.Count; i++)
        {
            if (DistanceToSegment(point, path[i - 1], path[i]) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    private static List<List<RecordedPoint>> BuildRuns(
        IReadOnlyList<RecordedPoint> points,
        IReadOnlyList<bool> erased)
    {
        var runs = new List<List<RecordedPoint>>();
        var current = new List<RecordedPoint>();
        for (var index = 0; index < points.Count; index++)
        {
            if (!erased[index])
            {
                current.Add(points[index]);
                continue;
            }

            if (current.Count > 0)
            {
                runs.Add(current);
                current = [];
            }
        }

        if (current.Count > 0)
        {
            runs.Add(current);
        }

        return runs;
    }

    private static List<RecordedPoint> NormalizePhases(List<RecordedPoint> points)
    {
        var normalized = new List<RecordedPoint>(points.Count);
        for (var index = 0; index < points.Count; index++)
        {
            var phase = index == 0
                ? RecordedPointPhase.Begin
                : index == points.Count - 1
                    ? RecordedPointPhase.End
                    : RecordedPointPhase.Move;
            normalized.Add(points[index] with { Phase = phase });
        }

        return normalized;
    }

    private static double Distance(SelectionPoint a, SelectionPoint b)
    {
        return Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
    }

    private static double DistanceToSegment(
        SelectionPoint point,
        SelectionPoint start,
        SelectionPoint end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        if (dx == 0 && dy == 0)
        {
            return Distance(point, start);
        }

        var t = ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / ((dx * dx) + (dy * dy));
        t = Math.Clamp(t, 0, 1);
        var projection = new SelectionPoint(start.X + (t * dx), start.Y + (t * dy));
        return Distance(point, projection);
    }
}
