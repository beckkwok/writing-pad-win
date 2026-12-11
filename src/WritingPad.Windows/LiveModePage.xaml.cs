using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WritingPad.Core.Connectivity;
using WritingPad.Core.Editing;
using WritingPad.Core.Export;
using WritingPad.Core.Live;
using WritingPad.Core.Pages;
using WritingPad.Core.Recorded;

namespace WritingPad_Windows;

public sealed partial class LiveModePage : Page
{
    private const int RawMaxX = 29700;
    private const int RawMaxY = 21600;
    private const double NoteWidth = RawMaxY;
    private const double NoteHeight = RawMaxX;

    private static readonly Color InkColor = Color.FromArgb(255, 24, 72, 140);
    private static readonly Color BorderColor = Color.FromArgb(255, 210, 210, 210);

    private readonly ConcurrentQueue<RecordedPoint> _incoming = new();
    private readonly List<RecordedPoint> _points = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DispatcherTimer _autoSaveTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private readonly ReconnectPolicy _reconnectPolicy = new(
        maxAttempts: 8,
        initialDelay: TimeSpan.FromSeconds(1),
        maxDelay: TimeSpan.FromSeconds(15));
    private readonly string _lastSessionPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WritingPad",
        "live",
        "last-session.json");
    private LiveModeSession? _session;
    private CancellationTokenSource? _reconnectCancellation;
    private int _lastSavedPointCount;
    private bool _hasUnsavedPage;
    private bool _isReconnecting;
    private bool _isLive;
    private float _zoom = 1f;

    public LiveModePage()
    {
        InitializeComponent();
        _timer.Tick += OnTimerTick;
        _autoSaveTimer.Tick += OnAutoSaveTick;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private LiveModeSession CreateSession()
    {
        var session = new LiveModeSession();
        session.PointReceived += point => _incoming.Enqueue(point);
        session.StatusChanged += message =>
            DispatcherQueue.TryEnqueue(() => StatusText.Text = message);
        session.StateChanged += status =>
            DispatcherQueue.TryEnqueue(() => ConnectionStatusService.Current.Set(status));
        session.Disconnected += () =>
            DispatcherQueue.TryEnqueue(OnSessionDisconnected);
        return session;
    }

    private void OnSessionDisconnected()
    {
        if (_isReconnecting)
        {
            return;
        }

        _ = HandleDisconnectedAsync();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ConnectionStatusService.Current.Changed += OnConnectionStatusChanged;
        BatteryStatusService.Current.Changed += OnBatteryChanged;
        UpdateSessionButton();
        UpdateDeviceStatus();

        var result = await LiveSessionStore.LoadAsync(_lastSessionPath);
        if (result.Status == LiveSessionLoadStatus.Loaded && result.Points.Count > 0)
        {
            _points.Clear();
            _points.AddRange(result.Points);
            _lastSavedPointCount = result.Points.Count;
            _hasUnsavedPage = !await PageExistsForPointsAsync(result.Points);
            StatusText.Text = _hasUnsavedPage
                ? $"Loaded unsaved live session | {_points.Count} points"
                : $"Loaded saved live session | {_points.Count} points";
            Canvas.Invalidate();
        }
        else if (result.Exception is not null)
        {
            await AppendLiveLogAsync(result.Exception);
            StatusText.Text = $"Could not load last live session: {result.Exception.Message}";
        }

        UpdateTelemetry();
    }

    private async void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ConnectionStatusService.Current.Changed -= OnConnectionStatusChanged;
        BatteryStatusService.Current.Changed -= OnBatteryChanged;
        await StopSessionAsync();
    }

    private void OnConnectionStatusChanged(ConnectionStatus status)
    {
        DispatcherQueue.TryEnqueue(UpdateDeviceStatus);
    }

    private void OnBatteryChanged()
    {
        DispatcherQueue.TryEnqueue(UpdateDeviceStatus);
    }

    private void UpdateSessionButton()
    {
        var active = _session is not null || _isReconnecting;
        var connecting = active && !_isLive && !_isReconnecting;
        SessionText.Text = connecting
            ? "Connecting..."
            : _isLive
                ? "Stop Live"
                : _isReconnecting
                    ? "Stop Live"
                    : "Start Live";
        AutomationProperties.SetName(SessionButton, SessionText.Text);
        SessionIcon.Symbol = connecting
            ? Symbol.Sync
            : _isLive || _isReconnecting
                ? Symbol.Stop
                : Symbol.Play;
        SessionButton.Background = new SolidColorBrush(_isLive || _isReconnecting
            ? Color.FromArgb(255, 198, 40, 40)
            : connecting
                ? Color.FromArgb(255, 176, 106, 0)
                : Color.FromArgb(255, 0, 120, 212));
        SessionButton.Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255));
        UpdateDeviceStatus();
        UpdateTelemetry();
    }

    private void UpdateDeviceStatus()
    {
        var state = ConnectionStatusService.Current.Status.State;
        var connecting = (_session is not null && !_isLive)
            || state is ConnectionState.Scanning
                or ConnectionState.Connecting
                or ConnectionState.Authorizing;
        var connected = _isLive || state == ConnectionState.Live;
        StatusLight.Fill = new SolidColorBrush(
            connected
                ? Color.FromArgb(255, 46, 125, 50)
                : connecting || _isReconnecting
                    ? Color.FromArgb(255, 176, 106, 0)
                    : Color.FromArgb(255, 150, 150, 150));
        DeviceStatusText.Text = _isLive
            ? "Live"
            : _isReconnecting
                ? "Reconnecting"
                : connecting
                    ? "Connecting"
                    : connected
                        ? "Connected"
                        : "Disconnected";
        DeviceAddressText.Text = AddressBox.Text;
        var reading = BatteryStatusService.Current.Reading;
        BatteryDetailText.Text = reading is null
            ? "Battery: --"
            : $"Battery: {reading.Value.Level}%";
    }

    private void UpdateTelemetry()
    {
        if (_points.Count == 0)
        {
            TelemetryText.Text = "No session · 0 pts";
            return;
        }

        var state = _session is not null ? "● Streaming" : "Saved session";
        TelemetryText.Text = $"{state} · {_points.Count:N0} pts";
    }

    private void AddressBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        DeviceAddressText.Text = AddressBox.Text;
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (_reconnectCancellation is not null)
        {
            _reconnectCancellation.Cancel();
            _isReconnecting = false;
        }

        if (_session is not null)
        {
            await StopSessionAsync();
        }

        await StartLiveAsync();
    }

    private async void ClearCanvas_Click(object sender, RoutedEventArgs e)
    {
        if (_points.Count == 0)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "Clear canvas?",
            Content = "Discard the current live drawing and clear the saved session?",
            PrimaryButtonText = "Clear",
            CloseButtonText = "Cancel",
            XamlRoot = XamlRoot
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        _points.Clear();
        while (_incoming.TryDequeue(out _))
        {
        }

        ClearLastSession();
        _hasUnsavedPage = false;
        StatusText.Text = "Canvas cleared.";
        UpdateTelemetry();
        Canvas.Invalidate();
    }
    private async void SessionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_session is null && !_isReconnecting)
        {
            await StartLiveAsync();
        }
        else
        {
            await StopSessionAsync();
            StatusText.Text = _points.Count == 0 ? "Stopped." : $"Stopped | {_points.Count} points";
        }
    }

    private async Task StartLiveAsync()
    {
        if (_session is not null || _isReconnecting)
        {
            return;
        }

        if (!ulong.TryParse(
                AddressBox.Text.Replace(":", string.Empty),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out var address))
        {
            StatusText.Text = "Invalid Bluetooth address.";
            ConnectionStatusService.Current.Set(
                ConnectionStatus.Failed(ConnectionFailureReason.ConnectFailed) with
                {
                    Message = "Invalid Slate Bluetooth address."
                });
            return;
        }

        if (!await ConfirmUnsavedAsync("starting a new session"))
        {
            return;
        }

        _points.Clear();
        _lastSavedPointCount = 0;
        _hasUnsavedPage = false;
        while (_incoming.TryDequeue(out _))
        {
        }

        _session = CreateSession();

        UpdateSessionButton();
        StatusText.Text = "Starting live mode...";

        try
        {
            await _session.StartAsync(address);
            _isLive = true;
            UpdateSessionButton();
            _timer.Start();
            _autoSaveTimer.Start();
            Canvas.Invalidate();
        }
        catch (Exception exception)
        {
            var message = exception.Message;
            await StopSessionAsync();
            StatusText.Text = message;
            ConnectionStatusService.Current.Set(
                ConnectionStatus.Failed(ConnectionFailureReason.ConnectFailed) with
                {
                    Message = message
                });
            await AppendLiveLogAsync(exception);
        }
    }

    private async void Back_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmUnsavedAsync("leaving live mode"))
        {
            return;
        }

        await StopSessionAsync();
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
    }

    private void OnTimerTick(object? sender, object e)
    {
        var changed = false;
        while (_incoming.TryDequeue(out var point))
        {
            _points.Add(point);
            changed = true;
        }

        if (changed)
        {
            _hasUnsavedPage = true;
            StatusText.Text = $"Live mode | {_points.Count} points";
            UpdateTelemetry();
            Canvas.Invalidate();
        }
    }

    private static async Task AppendLiveLogAsync(Exception exception)
    {
        try
        {
            var logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WritingPad",
                "logs");
            Directory.CreateDirectory(logDirectory);
            await File.AppendAllTextAsync(
                Path.Combine(logDirectory, "live.log"),
                $"{DateTimeOffset.Now:O} {exception}{Environment.NewLine}");
        }
        catch (Exception logException)
        {
            System.Diagnostics.Debug.WriteLine(logException);
        }
    }

    private async Task HandleDisconnectedAsync()
    {
        if (_isReconnecting)
        {
            return;
        }

        _isReconnecting = true;
        _isLive = false;
        _timer.Stop();
        _autoSaveTimer.Stop();
        var session = _session;
        _session = null;
        if (session is not null)
        {
            await session.DisposeAsync();
        }

        await SaveLastSessionAsync();
        UpdateSessionButton();
        StatusText.Text = "Slate disconnected. Reconnecting...";
        ConnectionStatusService.Current.Set(ConnectionStatus.Reconnecting);
        _ = ReconnectAsync();
    }

    private async Task ReconnectAsync()
    {
        if (!ulong.TryParse(
                AddressBox.Text.Replace(":", string.Empty),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out var address))
        {
            FailReconnect("Invalid Slate Bluetooth address.");
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _reconnectCancellation = cancellation;
        try
        {
            for (var attempt = 1; attempt <= _reconnectPolicy.MaxAttempts; attempt++)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                var message = $"Reconnecting... attempt {attempt}/{_reconnectPolicy.MaxAttempts}";
                StatusText.Text = message;
                ConnectionStatusService.Current.Set(
                    ConnectionStatus.Reconnecting with { Message = message });

                var candidate = CreateSession();
                try
                {
                    await candidate.StartAsync(
                        address,
                        TimeSpan.FromSeconds(10),
                        cancellation.Token);
                    cancellation.Token.ThrowIfCancellationRequested();
                    _session = candidate;
                    _isReconnecting = false;
                    _isLive = true;
                    UpdateSessionButton();
                    _timer.Start();
                    _autoSaveTimer.Start();
                    StatusText.Text = "Reconnected. Live mode active.";
                    ConnectionStatusService.Current.Set(ConnectionStatus.Live);
                    return;
                }
                catch (OperationCanceledException)
                {
                    await candidate.DisposeAsync();
                    return;
                }
                catch (Exception exception)
                {
                    await candidate.DisposeAsync();
                    await AppendLiveLogAsync(exception);
                    if (attempt >= _reconnectPolicy.MaxAttempts)
                    {
                        break;
                    }

                    var delay = _reconnectPolicy.GetDelay(attempt);
                    StatusText.Text =
                        $"Reconnect attempt {attempt}/{_reconnectPolicy.MaxAttempts} failed; " +
                        $"retrying in {delay.TotalSeconds:0}s.";
                    try
                    {
                        await Task.Delay(delay, cancellation.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
            }

            FailReconnect("Could not reconnect to the Slate.");
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _isReconnecting = false;
            if (ReferenceEquals(_reconnectCancellation, cancellation))
            {
                _reconnectCancellation = null;
            }
        }
    }

    private void FailReconnect(string message)
    {
        _isReconnecting = false;
        _isLive = false;
        UpdateSessionButton();
        StatusText.Text = $"{message} Your drawing is saved locally; save as page or try again.";
        ConnectionStatusService.Current.Set(
            ConnectionStatus.Failed(ConnectionFailureReason.PadDisconnected, hasUnsavedData: true) with
            {
                Message = message
            });
    }

    private async Task StopSessionAsync()
    {
        _reconnectCancellation?.Cancel();
        _timer.Stop();
        _autoSaveTimer.Stop();
        var session = _session;
        _session = null;
        _isLive = false;
        if (session is not null)
        {
            await session.StopAsync();
            await session.DisposeAsync();
        }

        UpdateSessionButton();
        await SaveLastSessionAsync();
    }

    private async void OnAutoSaveTick(object? sender, object e)
    {
        if (_points.Count == 0 || _points.Count == _lastSavedPointCount)
        {
            return;
        }

        try
        {
            await SaveLastSessionAsync();
        }
        catch
        {
        }
    }

    private async Task SaveLastSessionAsync()
    {
        if (_points.Count == 0)
        {
            return;
        }

        var snapshot = _points.ToList();
        await _saveLock.WaitAsync();
        try
        {
            await LiveSessionStore.SaveAsync(_lastSessionPath, snapshot);
            _lastSavedPointCount = snapshot.Count;
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private void Canvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        DrawLive(args.DrawingSession, (float)sender.ActualWidth, (float)sender.ActualHeight, _zoom);
    }

    private async void SaveAsPage_Click(object sender, RoutedEventArgs e)
    {
        await SaveAsPageAsync();
    }

    private async Task<bool> SaveAsPageAsync()
    {
        if (_points.Count == 0)
        {
            StatusText.Text = "Nothing to save.";
            return false;
        }

        var id = GetSessionId(_points);
        var segmentsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WritingPad",
            "live-segments");
        Directory.CreateDirectory(segmentsDirectory);
        var segmentPath = Path.Combine(segmentsDirectory, $"{id}.json");
        var segment = new LiveSegmentFile(id, DateTimeOffset.UtcNow, _points.ToList());
        await LiveSegmentSerializer.SaveAsync(segmentPath, segment);

        var pagesPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WritingPad",
            "pages.json");
        var store = await PageStore.LoadAsync(pagesPath);
        var page = store.FindPageForSegment(id) ?? store.CreatePage(id, DateTimeOffset.UtcNow);
        await store.SaveAsync(pagesPath);
        _hasUnsavedPage = false;
        StatusText.Text = $"Saved live session as page {page.Id[..8]}";
        UpdateTelemetry();
        return true;
    }

    public bool HasUnsavedPage => _hasUnsavedPage && _points.Count > 0;

    public async Task<bool> ConfirmUnsavedBeforeCloseAsync()
    {
        return await ConfirmUnsavedAsync("closing the app");
    }

    private async Task<bool> ConfirmUnsavedAsync(string action)
    {
        if (!HasUnsavedPage)
        {
            return true;
        }

        var dialog = new ContentDialog
        {
            Title = "Unsaved live drawing",
            Content = $"Save this live drawing as a page before {action}?",
            PrimaryButtonText = "Save as page",
            SecondaryButtonText = "Discard",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            return await SaveAsPageAsync();
        }

        if (result == ContentDialogResult.Secondary)
        {
            ClearLastSession();
            _points.Clear();
            while (_incoming.TryDequeue(out _))
            {
            }

            _hasUnsavedPage = false;
            return true;
        }

        return false;
    }

    private void ClearLastSession()
    {
        if (File.Exists(_lastSessionPath))
        {
            File.Delete(_lastSessionPath);
        }

        _lastSavedPointCount = 0;
    }

    private async Task<bool> PageExistsForPointsAsync(IReadOnlyList<RecordedPoint> points)
    {
        var id = GetSessionId(points);
        var pagesPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WritingPad",
            "pages.json");
        var store = await PageStore.LoadAsync(pagesPath);
        return store.FindPageForSegment(id) is not null;
    }

    private static string GetSessionId(IReadOnlyList<RecordedPoint> points)
    {
        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(points))))
            .ToLowerInvariant();
    }


    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (!CanExport())
        {
            return;
        }

        var path = Path.Combine(GetExportDirectory(), "live.png");
        await PageRenderer.RenderPageToPngAsync(CreateLiveSegments(), 1400, 900, path);
        StatusText.Text = $"Exported {path}";
    }

    private async void ExportJpeg_Click(object sender, RoutedEventArgs e)
    {
        if (!CanExport())
        {
            return;
        }

        var path = Path.Combine(GetExportDirectory(), "live.jpg");
        await PageRenderer.RenderPageToImageAsync(
            CreateLiveSegments(),
            1400,
            1900,
            path,
            CanvasBitmapFileFormat.Jpeg);
        StatusText.Text = $"Exported {path}";
    }

    private void ExportSvg_Click(object sender, RoutedEventArgs e)
    {
        if (!CanExport())
        {
            return;
        }

        var path = Path.Combine(GetExportDirectory(), "live.svg");
        var page = CreateLivePage();
        var strokes = StrokeExtractor.Extract([page]);
        File.WriteAllText(path, SvgExporter.Export(strokes));
        StatusText.Text = $"Exported {path}";
    }

    private async void ExportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (!CanExport())
        {
            return;
        }

        var path = Path.Combine(GetExportDirectory(), "live.pdf");
        await PageRenderer.RenderPageToPdfAsync(CreateLiveSegments(), 1400, 1900, path);
        StatusText.Text = $"Exported {path}";
    }

    private bool CanExport()
    {
        if (_points.Count == 0)
        {
            StatusText.Text = "Nothing to export.";
            return false;
        }

        return true;
    }

    private static string GetExportDirectory()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WritingPad",
            "exports");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private IReadOnlyList<LoadedSegment> CreateLiveSegments()
    {
        var page = CreateLivePage();
        var id = GetSessionId(_points);
        var info = new ImportSegment(
            id,
            string.Empty,
            DateTimeOffset.UtcNow,
            _points.Count,
            _points.Count(point => point.Phase == RecordedPointPhase.Begin),
            0,
            0);
        return [new LoadedSegment(info, page)];
    }

    private RecordedPage CreateLivePage()
    {
        var page = new RecordedPage { FileVersion = 0 };
        page.Points.AddRange(_points);
        return page;
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(_zoom + 0.1f);
    }

    private void ZoomOut_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(_zoom - 0.1f);
    }

    private void ZoomFit_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(1f);
    }

    private void SetZoom(float zoom)
    {
        _zoom = Math.Clamp(zoom, 0.25f, 3f);
        ZoomText.Text = $"{_zoom * 100:0}%";
        Canvas.Invalidate();
    }
    private void DrawLive(CanvasDrawingSession session, float width, float height, float zoom = 1f)
    {
        session.Clear(Color.FromArgb(255, 255, 255, 255));

        var margin = 24f;
        var scale = (float)Math.Min(
            (width - (2 * margin)) / NoteWidth,
            (height - (2 * margin)) / NoteHeight);
        if (scale <= 0)
        {
            return;
        }

        scale *= Math.Clamp(zoom, 0.05f, 10f);
        var offsetX = (width - ((float)NoteWidth * scale)) / 2f;
        var offsetY = (height - ((float)NoteHeight * scale)) / 2f;
        session.DrawRectangle(
            offsetX,
            offsetY,
            (float)NoteWidth * scale,
            (float)NoteHeight * scale,
            BorderColor,
            1f);

        Vector2? previous = null;
        var drawing = false;
        foreach (var point in _points)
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
                if (drawing && previous.HasValue && point.Pressure > 0)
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
