using System.Text.Json.Serialization;
using WritingPad.Core.Editing;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Recognition;

public enum RecognitionResultStatus
{
    Current,
    Stale,
    Failed
}

public enum RecognitionSourceScopeKind
{
    WholePage,
    SelectedStrokes,
    Region
}

public enum RecognitionBlockKind
{
    Text,
    Shape
}

public sealed record RecognitionPoint(double X, double Y);

public sealed record RecognitionBounds(double X, double Y, double Width, double Height);

public sealed record RecognitionSourceScope
{
    public RecognitionSourceScopeKind Kind { get; init; } = RecognitionSourceScopeKind.WholePage;

    public List<string> StrokeIds { get; init; } = [];

    public RecognitionBounds? Region { get; init; }
}

public sealed record RecognitionBlock
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public RecognitionBlockKind Kind { get; init; } = RecognitionBlockKind.Text;

    public string RecognizedText { get; init; } = string.Empty;

    public string ShapeKind { get; init; } = string.Empty;

    public RecognitionBounds Bounds { get; init; } = new(0, 0, 0, 0);

    public List<RecognitionPoint> RotatedPolygon { get; init; } = [];

    public int ReadingOrder { get; init; }

    public List<string> SourceStrokeIds { get; init; } = [];

    public double? Confidence { get; init; }

    public List<string> Alternates { get; init; } = [];

    public string? EditedText { get; init; }

    [JsonIgnore]
    public bool IsEdited => EditedText is not null;

    [JsonIgnore]
    public string EffectiveText => EditedText ?? RecognizedText;

    public RecognitionBlock WithEditedText(string? editedText)
    {
        return this with { EditedText = editedText };
    }
}

public sealed record RecognitionResult
{
    public int SchemaVersion { get; init; } = StorageSchema.CurrentVersion;

    public string PageId { get; init; } = string.Empty;

    public RecognitionSourceScope Source { get; init; } = new();

    public string SourceRevision { get; init; } = string.Empty;

    public string Language { get; init; } = string.Empty;

    public string Provider { get; init; } = string.Empty;

    public RecognitionResultStatus Status { get; init; } = RecognitionResultStatus.Current;

    public string? ErrorMessage { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }

    public List<RecognitionBlock> Blocks { get; init; } = [];

    public bool IsStaleFor(EditablePageDocument document)
    {
        return Status == RecognitionResultStatus.Stale ||
               !string.Equals(
                   SourceRevision,
                   RecognitionSourceRevision.Compute(document),
                   StringComparison.Ordinal);
    }

    public RecognitionResult MarkStaleIfInkChanged(
        EditablePageDocument document,
        DateTimeOffset now)
    {
        if (Status is RecognitionResultStatus.Stale or RecognitionResultStatus.Failed)
        {
            return this;
        }

        return string.Equals(
            SourceRevision,
            RecognitionSourceRevision.Compute(document),
            StringComparison.Ordinal)
            ? this
            : this with
            {
                Status = RecognitionResultStatus.Stale,
                UpdatedAt = now
            };
    }
}
