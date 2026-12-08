namespace WritingPad.Core.Editing;

public static class LayerOperations
{
    public static EditableLayerRecord AddLayer(EditablePageDocument document, string name)
    {
        var layer = new EditableLayerRecord(
            Guid.NewGuid().ToString("N"),
            string.IsNullOrWhiteSpace(name) ? "New layer" : name.Trim(),
            NextSortOrder(document),
            []);
        document.Layers.Add(layer);
        Normalize(document);
        return layer;
    }

    public static bool DeleteLayer(EditablePageDocument document, string layerId)
    {
        var removed = document.Layers.RemoveAll(layer => layer.Id == layerId) > 0;
        Normalize(document);
        return removed;
    }

    public static bool MoveLayer(EditablePageDocument document, string layerId, int delta)
    {
        var ordered = document.Layers.OrderBy(layer => layer.SortOrder).ToList();
        var index = ordered.FindIndex(layer => layer.Id == layerId);
        if (index < 0)
        {
            return false;
        }

        var target = Math.Clamp(index + delta, 0, ordered.Count - 1);
        if (target == index)
        {
            return false;
        }

        var layer = ordered[index];
        ordered.RemoveAt(index);
        ordered.Insert(target, layer);
        document.Layers.Clear();
        document.Layers.AddRange(ordered);
        Normalize(document);
        return true;
    }

    public static bool MergeWithPrevious(EditablePageDocument document, string layerId)
    {
        var ordered = document.Layers.OrderBy(layer => layer.SortOrder).ToList();
        var index = ordered.FindIndex(layer => layer.Id == layerId);
        if (index <= 0)
        {
            return false;
        }

        var previous = ordered[index - 1];
        var current = ordered[index];
        previous.Strokes.AddRange(current.Strokes);
        ordered.RemoveAt(index);
        document.Layers.Clear();
        document.Layers.AddRange(ordered);
        Normalize(document);
        return true;
    }

    public static bool SplitLayer(EditablePageDocument document, string layerId, int strokeIndex)
    {
        var layer = document.Layers.FirstOrDefault(candidate => candidate.Id == layerId);
        if (layer is null || strokeIndex <= 0 || strokeIndex >= layer.Strokes.Count)
        {
            return false;
        }

        var splitStrokes = layer.Strokes.Skip(strokeIndex).ToList();
        layer.Strokes.RemoveRange(strokeIndex, layer.Strokes.Count - strokeIndex);
        var newLayer = new EditableLayerRecord(
            Guid.NewGuid().ToString("N"),
            $"{layer.Name} part 2",
            layer.SortOrder + 1,
            splitStrokes);
        document.Layers.Add(newLayer);
        Normalize(document);
        return true;
    }

    public static EditableLayerRecord CloneLayer(EditableLayerRecord source)
    {
        return source with
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = $"{source.Name} copy",
            SortOrder = 0,
            Strokes = source.Strokes
                .Select(stroke => stroke with
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Points = [.. stroke.Points]
                })
                .ToList()
        };
    }

    public static EditableLayerRecord PasteLayer(
        EditablePageDocument document,
        EditableLayerRecord source)
    {
        var copy = CloneLayer(source);
        var layer = copy with { SortOrder = NextSortOrder(document) };
        document.Layers.Add(layer);
        Normalize(document);
        return layer;
    }

    public static bool ToggleVisibility(EditablePageDocument document, string layerId)
    {
        var index = document.Layers.FindIndex(layer => layer.Id == layerId);
        if (index < 0)
        {
            return false;
        }

        document.Layers[index] = document.Layers[index] with
        {
            IsVisible = !document.Layers[index].IsVisible
        };
        return true;
    }

    private static int NextSortOrder(EditablePageDocument document)
    {
        return document.Layers.Count == 0
            ? 0
            : document.Layers.Max(layer => layer.SortOrder) + 1;
    }

    private static void Normalize(EditablePageDocument document)
    {
        var ordered = document.Layers.ToList();
        document.Layers.Clear();
        for (var index = 0; index < ordered.Count; index++)
        {
            document.Layers.Add(ordered[index] with { SortOrder = index });
        }
    }
}

