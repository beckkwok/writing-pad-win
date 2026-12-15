using WritingPad.Core.Recorded;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Editing;

public sealed record EditableStrokeRecord(
    string Id,
    List<RecordedPoint> Points);

public sealed record EditableLayerRecord(
    string Id,
    string Name,
    int SortOrder,
    List<EditableStrokeRecord> Strokes)
{
    public bool IsVisible { get; init; } = true;
}

public sealed record EditableTextRecord(
    string Id,
    string Text,
    double X,
    double Y,
    double FontSize,
    string FontFamily,
    string Color)
{
    public bool IsBold { get; init; }

    public bool IsItalic { get; init; }
}

public sealed record EditablePageDocument(string PageId)
{
    public int SchemaVersion { get; init; } = StorageSchema.CurrentVersion;

    public List<EditableLayerRecord> Layers { get; init; } = [];

    public List<EditableTextRecord> Texts { get; init; } = [];

    public EditablePageDocument DeepClone()
    {
        return this with
        {
            Layers = Layers
                .Select(layer => layer with
                {
                    Strokes = layer.Strokes
                        .Select(stroke => stroke with { Points = [.. stroke.Points] })
                        .ToList()
                })
                .ToList(),
            Texts = [.. Texts]
        };
    }

    public IEnumerable<RecordedPoint> FlattenPoints()
    {
        return Layers
            .Where(layer => layer.IsVisible)
            .OrderBy(layer => layer.SortOrder)
            .SelectMany(layer => layer.Strokes)
            .SelectMany(stroke => stroke.Points);
    }
}

public static class EditablePageFactory
{
    public static EditablePageDocument FromPages(
        string pageId,
        IEnumerable<RecordedPage> pages)
    {
        var layers = new List<EditableLayerRecord>();
        var layerIndex = 0;
        foreach (var page in pages)
        {
            var strokes = StrokeExtractor.Extract([page])
                .Select(stroke => new EditableStrokeRecord(
                    Guid.NewGuid().ToString("N"),
                    [.. stroke.Points]))
                .ToList();
            layers.Add(new EditableLayerRecord(
                Guid.NewGuid().ToString("N"),
                $"Layer {layerIndex + 1}",
                layerIndex,
                strokes));
            layerIndex++;
        }

        return new EditablePageDocument(pageId) { Layers = layers };
    }
}
