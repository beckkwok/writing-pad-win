using WritingPad.Core.Recorded;

namespace WritingPad.Core.Editing;

public static class SelectionOperations
{
    public static List<EditableStrokeRecord> Copy(
        EditablePageDocument document,
        IEnumerable<string> strokeIds)
    {
        var ids = strokeIds.ToHashSet(StringComparer.Ordinal);
        return document.Layers
            .SelectMany(layer => layer.Strokes)
            .Where(stroke => ids.Contains(stroke.Id))
            .Select(stroke => stroke with { Points = [.. stroke.Points] })
            .ToList();
    }

    public static int Delete(
        EditablePageDocument document,
        IEnumerable<string> strokeIds)
    {
        var ids = strokeIds.ToHashSet(StringComparer.Ordinal);
        var removed = 0;
        foreach (var layer in document.Layers)
        {
            removed += layer.Strokes.RemoveAll(stroke => ids.Contains(stroke.Id));
        }

        return removed;
    }

    public static IReadOnlyList<EditableStrokeRecord> Paste(
        EditablePageDocument document,
        string layerId,
        IReadOnlyList<EditableStrokeRecord> clipboard)
    {
        var layer = document.Layers.FirstOrDefault(candidate => candidate.Id == layerId)
            ?? throw new KeyNotFoundException($"Layer {layerId} was not found.");
        var pasted = clipboard
            .Select(stroke => stroke with
            {
                Id = Guid.NewGuid().ToString("N"),
                Points = [.. stroke.Points]
            })
            .ToList();
        layer.Strokes.AddRange(pasted);
        return pasted;
    }

    public static int Transform(
        EditablePageDocument document,
        IEnumerable<string> strokeIds,
        Func<RecordedPoint, RecordedPoint> transform)
    {
        var ids = strokeIds.ToHashSet(StringComparer.Ordinal);
        var changed = 0;
        foreach (var layer in document.Layers)
        {
            for (var index = 0; index < layer.Strokes.Count; index++)
            {
                var stroke = layer.Strokes[index];
                if (!ids.Contains(stroke.Id))
                {
                    continue;
                }

                layer.Strokes[index] = stroke with
                {
                    Points = stroke.Points.Select(transform).ToList()
                };
                changed++;
            }
        }

        return changed;
    }
}
