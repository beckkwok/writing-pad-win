namespace WritingPad.Core.Editing;

public sealed class StrokeReplay
{
    private readonly IReadOnlyList<EditableStroke> _strokes;

    public StrokeReplay(IReadOnlyList<EditableStroke> strokes)
    {
        _strokes = strokes;
    }

    public int StrokeCount => _strokes.Count;

    public int VisibleStrokeCount { get; private set; }

    public bool IsComplete => VisibleStrokeCount >= _strokes.Count;

    public IReadOnlyList<EditableStroke> VisibleStrokes =>
        _strokes.Take(VisibleStrokeCount).ToList();

    public bool Next()
    {
        if (IsComplete)
        {
            return false;
        }

        VisibleStrokeCount++;
        return true;
    }

    public bool Previous()
    {
        if (VisibleStrokeCount == 0)
        {
            return false;
        }

        VisibleStrokeCount--;
        return true;
    }

    public void Reset()
    {
        VisibleStrokeCount = 0;
    }
}
