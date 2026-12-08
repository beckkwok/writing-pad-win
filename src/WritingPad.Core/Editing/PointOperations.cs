using WritingPad.Core.Recorded;

namespace WritingPad.Core.Editing;

public sealed record PointHit(string StrokeId, int PointIndex, double Distance);

public static class PointOperations
{
    public static PointHit? FindNearest(
        EditablePageDocument document,
        SelectionPoint target,
        Func<RecordedPoint, SelectionPoint> map,
        double maxDistance)
    {
        PointHit? best = null;
        foreach (var layer in document.Layers.Where(layer => layer.IsVisible))
        {
            foreach (var stroke in layer.Strokes)
            {
                for (var index = 0; index < stroke.Points.Count; index++)
                {
                    var point = stroke.Points[index];
                    var candidate = map(point);
                    var distance = Math.Sqrt(
                        Math.Pow(candidate.X - target.X, 2)
                        + Math.Pow(candidate.Y - target.Y, 2));
                    if (distance <= maxDistance
                        && (best is null || distance < best.Distance))
                    {
                        best = new PointHit(stroke.Id, index, distance);
                    }
                }
            }
        }

        return best;
    }

    public static bool MovePoint(
        EditablePageDocument document,
        string strokeId,
        int pointIndex,
        RecordedPoint replacement)
    {
        var stroke = FindStroke(document, strokeId);
        if (stroke is null || pointIndex < 0 || pointIndex >= stroke.Points.Count)
        {
            return false;
        }

        stroke.Points[pointIndex] = replacement;
        return true;
    }

    public static bool DeletePoint(
        EditablePageDocument document,
        string strokeId,
        int pointIndex)
    {
        var layer = document.Layers.FirstOrDefault(candidate =>
            candidate.Strokes.Any(stroke => stroke.Id == strokeId));
        if (layer is null)
        {
            return false;
        }

        var stroke = layer.Strokes.First(candidate => candidate.Id == strokeId);
        if (pointIndex < 0 || pointIndex >= stroke.Points.Count)
        {
            return false;
        }

        stroke.Points.RemoveAt(pointIndex);
        if (stroke.Points.Count < 2)
        {
            layer.Strokes.Remove(stroke);
        }
        else
        {
            NormalizePhases(stroke.Points);
        }

        return true;
    }

    public static bool InsertPoint(
        EditablePageDocument document,
        string strokeId,
        int pointIndex,
        RecordedPoint point)
    {
        var stroke = FindStroke(document, strokeId);
        if (stroke is null || pointIndex < 0 || pointIndex > stroke.Points.Count)
        {
            return false;
        }

        stroke.Points.Insert(pointIndex, point);
        NormalizePhases(stroke.Points);
        return true;
    }

    private static EditableStrokeRecord? FindStroke(
        EditablePageDocument document,
        string strokeId)
    {
        return document.Layers
            .SelectMany(layer => layer.Strokes)
            .FirstOrDefault(stroke => stroke.Id == strokeId);
    }

    private static void NormalizePhases(List<RecordedPoint> points)
    {
        for (var index = 0; index < points.Count; index++)
        {
            points[index] = points[index] with
            {
                Phase = index == 0
                    ? RecordedPointPhase.Begin
                    : index == points.Count - 1
                        ? RecordedPointPhase.End
                        : RecordedPointPhase.Move
            };
        }
    }
}
