using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.UI;
using WritingPad.Core.Live;
using WritingPad.Core.Pages;
using WritingPad.Core.Recorded;

namespace WritingPad_Windows;

public sealed partial class MainPage : Page
{
    private const int RawMaxX = 29700;
    private const int RawMaxY = 21600;
    private const double NoteWidth = RawMaxY;
    private const double NoteHeight = RawMaxX;

    private static readonly Color InkColor = Color.FromArgb(255, 24, 72, 140);
    private static readonly Color BorderColor = Color.FromArgb(255, 210, 210, 210);

    private readonly string _importsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WritingPad",
        "raw-imports");

    private readonly string _liveSegmentsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WritingPad",
        "live-segments");

    private readonly string _pagesPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WritingPad",
        "pages.json");

    private readonly List<LoadedSegment> _segments = [];
    private PageStore _pageStore = new();
    private LoadedSegment? _latest;
    private LoadedSegment? _previous;
    private PageDefinition? _candidatePage;
    private List<LoadedSegment> _mergedSegments = [];
    private List<LoadedSegment> _separateSegments = [];
    private bool _pendingDecision;
    private SyncReviewRequest? _reviewRequest;
    private Queue<LoadedSegment> _reviewQueue = new();
    private string? _lastReviewPageId;

    public MainPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _reviewRequest = e.Parameter as SyncReviewRequest;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await InitializeAsync();
        if (_reviewRequest is not null)
        {
            BeginReview();
            return;
        }

        var arguments = Environment.GetCommandLineArgs();
        if (arguments.Any(arg => arg.Equals("--export-previews", StringComparison.OrdinalIgnoreCase)))
        {
            await ExportPngAsync("merged.png", _mergedSegments);
            await ExportPngAsync("separate.png", _separateSegments);
        }
    }

    private void BeginReview()
    {
        _reviewQueue.Clear();
        _lastReviewPageId = null;
        foreach (var segmentId in _reviewRequest?.SegmentIds ?? [])
        {
            var segment = _segments.FirstOrDefault(item => item.Info.Id == segmentId);
            if (segment is not null)
            {
                _reviewQueue.Enqueue(segment);
            }
        }

        ReviewNext();
    }

    private void ReviewNext()
    {
        if (_reviewQueue.Count == 0)
        {
            Frame.Navigate(typeof(LibraryPage));
            return;
        }

        _latest = _reviewQueue.Dequeue();
        _separateSegments = [_latest];
        _candidatePage = _lastReviewPageId is null
            ? null
            : _pageStore.Pages.FirstOrDefault(page => page.Id == _lastReviewPageId);

        if (_candidatePage is null)
        {
            var previous = _segments
                .Where(item => item.Info.Id != _latest.Info.Id
                    && item.Info.ReceivedAt < _latest.Info.ReceivedAt)
                .OrderByDescending(item => item.Info.ReceivedAt)
                .FirstOrDefault();
            _candidatePage = previous is null
                ? null
                : _pageStore.FindPageForSegment(previous.Info.Id);
        }

        _previous = null;
        _mergedSegments = _candidatePage is null
            ? [_latest]
            : ResolveSegments(_candidatePage.SegmentIds);
        if (_mergedSegments.All(segment => segment.Info.Id != _latest.Info.Id))
        {
            _mergedSegments.Add(_latest);
        }

        _pendingDecision = true;
        InfoText.Text =
            $"Review import {_reviewQueue.Count + 1} remaining | " +
            (_candidatePage is null
                ? "no previous page; save as new page"
                : $"merge into page {_candidatePage.Id[..8]}");
        UpdateButtons();
        InvalidateCanvases();
    }

    private async void Reload_Click(object sender, RoutedEventArgs e)
    {
        await InitializeAsync();
    }

    private void Library_Click(object sender, RoutedEventArgs e)
    {
        Frame.Navigate(typeof(LibraryPage));
    }

    private void LiveMode_Click(object sender, RoutedEventArgs e)
    {
        Frame.Navigate(typeof(LiveModePage));
    }

    private async void Merge_Click(object sender, RoutedEventArgs e)
    {
        if (!_pendingDecision || _latest is null)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if (_candidatePage is not null)
        {
            _candidatePage = _pageStore.MergeIntoPage(_candidatePage, _latest.Info.Id, now);
        }
        else if (_previous is not null)
        {
            var page = _pageStore.CreatePage(_previous.Info.Id, now);
            _candidatePage = _pageStore.MergeIntoPage(page, _latest.Info.Id, now);
        }
        else
        {
            _candidatePage = _pageStore.CreatePage(_latest.Info.Id, now);
        }

        await _pageStore.SaveAsync(_pagesPath);
        _pendingDecision = false;
        _lastReviewPageId = _candidatePage.Id;
        _mergedSegments = ResolveSegments(_candidatePage.SegmentIds);
        _separateSegments = [_latest];
        InfoText.Text =
            $"Merged into page {_candidatePage.Id[..8]} | " +
            $"{_mergedSegments.Count} segments | {_mergedSegments.Sum(s => s.Page.Points.Count)} points";
        UpdateButtons();
        InvalidateCanvases();
        if (_reviewRequest is not null) ReviewNext();
    }

    private async void Keep_Click(object sender, RoutedEventArgs e)
    {
        if (!_pendingDecision || _latest is null)
        {
            return;
        }

        _candidatePage = _pageStore.CreatePage(_latest.Info.Id, DateTimeOffset.UtcNow);
        await _pageStore.SaveAsync(_pagesPath);
        _pendingDecision = false;
        _lastReviewPageId = _candidatePage.Id;
        _mergedSegments = ResolveSegments(_candidatePage.SegmentIds);
        _separateSegments = [_latest];
        InfoText.Text =
            $"Kept as new page {_candidatePage.Id[..8]} | " +
            $"{_separateSegments.Sum(s => s.Page.Points.Count)} points";
        UpdateButtons();
        InvalidateCanvases();
        if (_reviewRequest is not null) ReviewNext();
    }

    private async void ExportMerged_Click(object sender, RoutedEventArgs e)
    {
        await ExportPngAsync("merged.png", _mergedSegments);
    }

    private async void ExportSeparate_Click(object sender, RoutedEventArgs e)
    {
        await ExportPngAsync("separate.png", _separateSegments);
    }

    private async Task InitializeAsync()
    {
        _pageStore = await PageStore.LoadAsync(_pagesPath);
        _segments.Clear();

        if (!Directory.Exists(_importsDirectory))
        {
            InfoText.Text = "No raw imports directory found.";
            ClearState();
            return;
        }

        var files = Directory
            .EnumerateFiles(_importsDirectory, "*.bin")
            .Concat(
                Directory.Exists(_liveSegmentsDirectory)
                    ? Directory.EnumerateFiles(_liveSegmentsDirectory, "*.json")
                    : [])
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToList();

        foreach (var file in files)
        {
            var segment = await LoadSegmentAsync(file);
            if (segment is not null)
            {
                _segments.Add(segment);
            }
        }

        if (_segments.Count == 0)
        {
            InfoText.Text = "No raw imports found.";
            ClearState();
            return;
        }

        _latest = _segments[0];
        _separateSegments = [_latest];
        _previous = _segments.Skip(1).FirstOrDefault();

        var latestPage = _pageStore.FindPageForSegment(_latest.Info.Id);
        if (latestPage is not null)
        {
            _candidatePage = latestPage;
            _mergedSegments = ResolveSegments(latestPage.SegmentIds);
            _pendingDecision = false;
            InfoText.Text =
                $"Latest segment {_latest.Info.Id[..8]} is already in page {latestPage.Id[..8]} | " +
                $"{_mergedSegments.Sum(s => s.Page.Points.Count)} points";
        }
        else
        {
            _candidatePage = _previous is null
                ? null
                : _pageStore.FindPageForSegment(_previous.Info.Id);
            if (_candidatePage is not null)
            {
                _mergedSegments = ResolveSegments(_candidatePage.SegmentIds);
                if (_mergedSegments.All(segment => segment.Info.Id != _latest.Info.Id))
                {
                    _mergedSegments.Add(_latest);
                }
            }
            else if (_previous is not null)
            {
                _mergedSegments = [_previous, _latest];
            }
            else
            {
                _mergedSegments = [_latest];
            }

            _pendingDecision = true;
            InfoText.Text =
                $"New segment {_latest.Info.Id[..8]} ({_latest.Page.Points.Count} points) | " +
                (_previous is null
                    ? "no previous page"
                    : $"previous {_previous.Info.Id[..8]} ({_previous.Page.Points.Count} points)");
        }

        UpdateButtons();
        InvalidateCanvases();
    }

    private async Task<LoadedSegment?> LoadSegmentAsync(string file)
    {
        try
        {
            RecordedPage page;
            string id;
            DateTimeOffset receivedAt;
            if (Path.GetExtension(file).Equals(".json", StringComparison.OrdinalIgnoreCase))
            {
                var live = await LiveSegmentSerializer.LoadAsync(file);
                page = new RecordedPage { FileVersion = 0 };
                page.Points.AddRange(live.Points);
                page.StrokeCount = live.Points.Count(point => point.Phase == RecordedPointPhase.Begin);
                page.StartTimestampMilliseconds = live.Points.Count == 0 ? 0 : live.Points.Min(point => point.TimestampMilliseconds);
                page.EndTimestampMilliseconds = live.Points.Count == 0 ? 0 : live.Points.Max(point => point.TimestampMilliseconds);
                id = live.Id;
                receivedAt = live.CreatedAt;
            }
            else
            {
                var raw = await File.ReadAllBytesAsync(file);
                page = await Task.Run(() => RecordedFileDecoder.Decode(raw, 0));
                id = Path.GetFileNameWithoutExtension(file);
                receivedAt = new DateTimeOffset(File.GetLastWriteTimeUtc(file));
            }

            var info = new ImportSegment(
                id,
                file,
                receivedAt,
                page.Points.Count,
                page.StrokeCount,
                page.StartTimestampMilliseconds,
                page.EndTimestampMilliseconds);
            return new LoadedSegment(info, page);
        }
        catch (Exception exception)
        {
            InfoText.Text = $"Failed to load {Path.GetFileName(file)}: {exception.Message}";
            return null;
        }
    }

    private List<LoadedSegment> ResolveSegments(IEnumerable<string> segmentIds)
    {
        var result = new List<LoadedSegment>();
        foreach (var id in segmentIds)
        {
            var segment = _segments.FirstOrDefault(candidate => candidate.Info.Id == id);
            if (segment is not null)
            {
                result.Add(segment);
            }
        }

        return result;
    }

    private void ClearState()
    {
        _latest = null;
        _previous = null;
        _candidatePage = null;
        _mergedSegments = [];
        _separateSegments = [];
        _pendingDecision = false;
        UpdateButtons();
        InvalidateCanvases();
    }

    private void UpdateButtons()
    {
        MergeButton.IsEnabled = _pendingDecision;
        KeepButton.IsEnabled = _pendingDecision;
    }

    private void InvalidateCanvases()
    {
        MergedCanvas.Invalidate();
        SeparateCanvas.Invalidate();
    }

    private void MergedCanvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        DrawSegments(args.DrawingSession, (float)sender.ActualWidth, (float)sender.ActualHeight, _mergedSegments);
    }

    private void SeparateCanvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        DrawSegments(args.DrawingSession, (float)sender.ActualWidth, (float)sender.ActualHeight, _separateSegments);
    }

    private async Task ExportPngAsync(string fileName, IReadOnlyList<LoadedSegment> segments)
    {
        if (segments.Count == 0)
        {
            InfoText.Text = "Nothing to export.";
            return;
        }

        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WritingPad",
            "exports");
        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, fileName);
        using var device = CanvasDevice.GetSharedDevice();
        using var renderTarget = new CanvasRenderTarget(device, 1400, 900, 96);
        using (var drawingSession = renderTarget.CreateDrawingSession())
        {
            DrawSegments(drawingSession, 1400, 900, segments);
        }

        await renderTarget.SaveAsync(path, CanvasBitmapFileFormat.Png);
        InfoText.Text = $"Exported {path}";
    }

    private void DrawSegments(
        CanvasDrawingSession session,
        float width,
        float height,
        IReadOnlyList<LoadedSegment> segments)
    {
        session.Clear(Color.FromArgb(255, 255, 255, 255));

        var allPoints = segments.SelectMany(segment => segment.Page.Points).ToList();
        if (allPoints.Count == 0)
        {
            return;
        }

        var margin = 24f;
        var minX = float.MaxValue;
        var minY = float.MaxValue;
        var maxX = float.MinValue;
        var maxY = float.MinValue;
        foreach (var point in allPoints)
        {
            var noteX = RawMaxY - point.Y;
            var noteY = point.X;
            minX = Math.Min(minX, noteX);
            minY = Math.Min(minY, noteY);
            maxX = Math.Max(maxX, noteX);
            maxY = Math.Max(maxY, noteY);
        }

        var contentWidth = Math.Max(1f, maxX - minX);
        var contentHeight = Math.Max(1f, maxY - minY);
        var scale = (float)Math.Min(
            (width - (2 * margin)) / contentWidth,
            (height - (2 * margin)) / contentHeight);
        if (scale <= 0)
        {
            return;
        }

        var offsetX = ((width - (contentWidth * scale)) / 2f) - (minX * scale);
        var offsetY = ((height - (contentHeight * scale)) / 2f) - (minY * scale);

        session.DrawRectangle(
            offsetX + (minX * scale),
            offsetY + (minY * scale),
            contentWidth * scale,
            contentHeight * scale,
            BorderColor,
            1f);

        foreach (var segment in segments)
        {
            DrawSegmentStrokes(session, segment.Page, offsetX, offsetY, scale);
        }
    }

    private static void DrawSegmentStrokes(
        CanvasDrawingSession session,
        RecordedPage page,
        float offsetX,
        float offsetY,
        float scale)
    {
        Vector2? previous = null;
        var drawing = false;

        foreach (var point in page.Points)
        {
            var mapped = Map(point, offsetX, offsetY, scale);

            if (point.Phase == RecordedPointPhase.Begin)
            {
                previous = mapped;
                drawing = true;
                continue;
            }

            if (point.Phase is RecordedPointPhase.Move or RecordedPointPhase.End)
            {
                if (drawing && previous.HasValue)
                {
                    var pressure = Math.Clamp((point.Pressure - 334f) / (2047f - 334f), 0f, 1f);
                    var thickness = 1.5f + (pressure * 4f);
                    session.DrawLine(previous.Value, mapped, InkColor, thickness);
                }

                previous = mapped;
                if (point.Phase == RecordedPointPhase.End)
                {
                    drawing = false;
                }
            }
        }
    }

    private static Vector2 Map(RecordedPoint point, float offsetX, float offsetY, float scale)
    {
        var noteX = RawMaxY - point.Y;
        var noteY = point.X;
        return new Vector2(
            offsetX + ((float)noteX * scale),
            offsetY + ((float)noteY * scale));
    }

    private sealed record LoadedSegment(ImportSegment Info, RecordedPage Page);
}

public sealed record SyncReviewRequest(IReadOnlyList<string> SegmentIds);


