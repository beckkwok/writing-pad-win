using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.UI;
using WritingPad.Core.Connectivity;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace WritingPad_Windows;

/// <summary>
/// The application window. This hosts a Frame that displays pages. Add your
/// UI and logic to MainPage.xaml / MainPage.xaml.cs instead of here so you
/// can use Page features such as navigation events and the Loaded lifecycle.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly ConnectionStatusService _connectionStatus = ConnectionStatusService.Current;
    private bool _allowClose;
    private bool _closePromptInProgress;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.SetIcon("Assets/AppIcon.ico");

        RootFrame.Navigated += OnRootFrameNavigated;
        _connectionStatus.Changed += OnConnectionStatusChanged;
        AppWindow.Closing += OnAppWindowClosing;
        Closed += (_, _) => _connectionStatus.Changed -= OnConnectionStatusChanged;
        UpdateConnectionStatus(_connectionStatus.Status);

        // Navigate the root frame to the live page or main page on startup.
        var arguments = Environment.GetCommandLineArgs();
        RootFrame.Navigate(
            arguments.Any(argument => argument.Equals("--live", StringComparison.OrdinalIgnoreCase))
                ? typeof(LiveModePage)
                : typeof(LibraryPage));
    }

    private async void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowClose)
        {
            return;
        }

        if (RootFrame.Content is not LiveModePage liveMode || !liveMode.HasUnsavedPage)
        {
            return;
        }

        args.Cancel = true;
        if (_closePromptInProgress)
        {
            return;
        }

        _closePromptInProgress = true;
        try
        {
            if (await liveMode.ConfirmUnsavedBeforeCloseAsync())
            {
                _allowClose = true;
                Close();
            }
        }
        finally
        {
            _closePromptInProgress = false;
        }
    }

    private void OnRootFrameNavigated(object sender, NavigationEventArgs e)
    {
        ConnectionFooter.Visibility =
            e.SourcePageType == typeof(LibraryPage)
            || e.SourcePageType == typeof(PagePreviewPage)
            || e.SourcePageType == typeof(LiveModePage)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void OnConnectionStatusChanged(ConnectionStatus status)
    {
        DispatcherQueue.TryEnqueue(() => UpdateConnectionStatus(status));
    }

    private void UpdateConnectionStatus(ConnectionStatus status)
    {
        var color = status.State switch
        {
            ConnectionState.Connected or ConnectionState.Live => Color.FromArgb(255, 22, 120, 62),
            ConnectionState.Scanning or ConnectionState.Connecting or ConnectionState.Authorizing
                or ConnectionState.Syncing or ConnectionState.Reconnecting => Color.FromArgb(255, 176, 106, 0),
            ConnectionState.Failed => Color.FromArgb(255, 176, 32, 32),
            _ => Color.FromArgb(255, 96, 96, 96)
        };

        ConnectionStateText.Text = status.State switch
        {
            ConnectionState.Connected => "Slate: connected",
            ConnectionState.Live => "Slate: live mode active",
            ConnectionState.Syncing => "Slate: syncing pages",
            ConnectionState.Scanning => "Slate: looking for pad",
            ConnectionState.Connecting => "Slate: connecting",
            ConnectionState.Authorizing => "Slate: authorizing",
            ConnectionState.Reconnecting => "Slate: reconnecting",
            ConnectionState.Failed => "Slate: connection problem",
            _ => "Slate: not connected"
        };
        ConnectionStateText.Foreground = new SolidColorBrush(color);
        ConnectionActionText.Text = status.HasUnsavedData
            ? $"{status.Message} {status.SuggestedAction}"
            : status.SuggestedAction;
    }
}
