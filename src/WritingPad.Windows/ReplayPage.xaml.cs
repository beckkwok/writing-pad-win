using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.UI;
using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad_Windows;

public sealed partial class ReplayPage : Page
{
    private const int RawMaxX = 29700;
    private const int RawMaxY = 21600;
    private const double NoteWidth = RawMaxY;
    private const double NoteHeight = RawMaxX;

    private static readonly Color InkColor = Color.FromArgb(255, 24, 72, 140);
    private static readonly Color BorderColor = Color.FromArgb(255, 210, 210, 210);

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private StrokeReplay? _replay;

    public ReplayPage()
    {
        InitializeComponent();
        _timer.Tick += OnTimerTick;
        Unloaded += (_, _) => _timer.Stop();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var pageId = e.Parameter as string;
        if (string.IsNullOrWhiteSpace(pageId))
        {
            ProgressText.Text = "No page selected.";
            return;
        }

        var catalog = await PageCatalog.LoadAsync();
        var page = catalog.Pages.FirstOrDefault(candidate => candidate.Id == pageId);
        if (page is null)
        {
            ProgressText.Text = "Page not found.";
            return;
        }

        var segments = catalog.Resolve(page);
        _replay = new StrokeReplay(StrokeExtractor.Extract(segments.Select(segment => segment.Page)));
        UpdateUi();
        Canvas.Invalidate();
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        _timer.Stop();
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        if (_replay is null)
        {
            return;
        }

        if (_timer.IsEnabled)
        {
            _timer.Stop();
            PlayButton.Content = "Play";
            return;
        }

        if (_replay.IsComplete)
        {
            _replay.Reset();
            Canvas.Invalidate();
        }

        _timer.Start();
        PlayButton.Content = "Pause";
        UpdateUi();
    }

    private void Previous_Click(object sender, RoutedEventArgs e)
    {
        if (_replay?.Previous() == true)
        {
            UpdateUi();
            Canvas.Invalidate();
        }
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_replay?.Next() == true)
        {
            UpdateUi();
            Canvas.Invalidate();
        }
    }

    private void Restart_Click(object sender, RoutedEventArgs e)
    {
        if (_replay is null)
        {
            return;
        }

        _timer.Stop();
        PlayButton.Content = "Play";
        _replay.Reset();
        UpdateUi();
        Canvas.Invalidate();
    }

    private void OnTimerTick(object? sender, object e)
    {
        if (_replay?.Next() != true)
        {
            _timer.Stop();
            PlayButton.Content = "Play";
        }

        UpdateUi();
        Canvas.Invalidate();
    }

    private void Speed_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SpeedBox.SelectedItem is ComboBoxItem item
            && int.TryParse(item.Tag?.ToString(), out var milliseconds))
        {
            _timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        }
    }

    private void UpdateUi()
    {
        if (_replay is null)
        {
            return;
        }

        ProgressText.Text = $"{_replay.VisibleStrokeCount} / {_replay.StrokeCount} strokes";
        PreviousButtonState();
    }

    private void PreviousButtonState()
    {
        // Keep the play label accurate when playback is advanced manually.
        if (!_timer.IsEnabled)
        {
            PlayButton.Content = "Play";
        }
    }

    private void Canvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        var session = args.DrawingSession;
        session.Clear(Color.FromArgb(255, 255, 255, 255));
        if (_replay is null)
        {
            return;
        }

        var width = (float)sender.ActualWidth;
        var height = (float)sender.ActualHeight;
        var margin = 24f;
        var scale = (float)Math.Min(
            (width - (2 * margin)) / NoteWidth,
            (height - (2 * margin)) / NoteHeight);
        if (scale <= 0)
        {
            return;
        }

        var offsetX = (width - ((float)NoteWidth * scale)) / 2f;
        var offsetY = (height - ((float)NoteHeight * scale)) / 2f;
        session.DrawRectangle(
            offsetX,
            offsetY,
            (float)NoteWidth * scale,
            (float)NoteHeight * scale,
            BorderColor,
            1f);

        foreach (var stroke in _replay.VisibleStrokes)
        {
            DrawStroke(session, stroke, offsetX, offsetY, scale);
        }
    }

    private static void DrawStroke(
        CanvasDrawingSession session,
        EditableStroke stroke,
        float offsetX,
        float offsetY,
        float scale)
    {
        Vector2? previous = null;
        var drawing = false;
        foreach (var point in stroke.Points)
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
                    session.DrawLine(previous.Value, mapped, InkColor, 0.5f + (pressure * 1.5f));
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
}
