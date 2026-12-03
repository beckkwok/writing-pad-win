namespace WritingPad.Core.Recorded;

public enum RecordedPointPhase
{
    None,
    Begin,
    Move,
    End,
    Hover
}

public readonly record struct RecordedPoint(
    ushort X,
    ushort Y,
    ushort Pressure,
    RecordedPointPhase Phase,
    long TimestampMilliseconds);

public readonly record struct RecordedPathDescriptor(
    long TimestampMilliseconds,
    byte Flags,
    bool NewLayer);

public sealed class RecordedPage
{
    public uint FileVersion { get; init; }

    public List<RecordedPoint> Points { get; } = [];

    public List<RecordedPathDescriptor> Descriptors { get; } = [];

    public int LostPointCount { get; set; }

    public int StrokeCount { get; set; }

    public long StartTimestampMilliseconds { get; set; }

    public long EndTimestampMilliseconds { get; set; }
}
