namespace WritingPad.Core.Connectivity;

public enum ConnectionState
{
    NotConnected,
    Scanning,
    Connecting,
    Authorizing,
    Connected,
    Live,
    Syncing,
    Reconnecting,
    Failed
}

public enum ConnectionFailureReason
{
    None,
    BluetoothUnavailable,
    PermissionDenied,
    PadNotAdvertising,
    ConnectFailed,
    ServiceDiscoveryFailed,
    CharacteristicMissing,
    AuthorizationRequired,
    AuthorizationTimeout,
    ModeSwitchFailed,
    WriteFailed,
    NotificationTimeout,
    PadDisconnected,
    DownloadTimeout,
    CrcMismatch,
    SyncFailed,
    LocalSaveFailed,
    FileParseFailed,
    UnsavedData
}

public sealed record ConnectionFailureInfo(string Message, string SuggestedAction);

public sealed record ConnectionStatus(
    ConnectionState State,
    ConnectionFailureReason FailureReason,
    string Message,
    string SuggestedAction,
    bool HasUnsavedData)
{
    public bool IsConnected => State is ConnectionState.Connected or ConnectionState.Live or ConnectionState.Syncing;

    public static ConnectionStatus NotConnected { get; } = new(
        ConnectionState.NotConnected,
        ConnectionFailureReason.None,
        "Slate not connected.",
        "Start live mode to connect.",
        false);

    public static ConnectionStatus Scanning { get; } = new(
        ConnectionState.Scanning,
        ConnectionFailureReason.None,
        "Looking for the Slate...",
        "Wake the Slate and press its button if it does not appear.",
        false);

    public static ConnectionStatus Connecting { get; } = new(
        ConnectionState.Connecting,
        ConnectionFailureReason.None,
        "Connecting to the Slate...",
        "Keep the Slate awake and nearby.",
        false);

    public static ConnectionStatus Authorizing { get; } = new(
        ConnectionState.Authorizing,
        ConnectionFailureReason.None,
        "Checking Slate authorization...",
        "Press the Slate button if authorization is requested.",
        false);

    public static ConnectionStatus Connected { get; } = new(
        ConnectionState.Connected,
        ConnectionFailureReason.None,
        "Slate connected.",
        "Live mode can start.",
        false);

    public static ConnectionStatus Live { get; } = new(
        ConnectionState.Live,
        ConnectionFailureReason.None,
        "Slate connected | live mode active.",
        "Keep the Slate awake. Save as a page when finished.",
        false);

    public static ConnectionStatus Syncing { get; } = new(
        ConnectionState.Syncing,
        ConnectionFailureReason.None,
        "Syncing pages from the Slate...",
        "Keep the Slate awake and nearby.",
        false);

    public static ConnectionStatus Reconnecting { get; } = new(
        ConnectionState.Reconnecting,
        ConnectionFailureReason.None,
        "Reconnecting to the Slate...",
        "Keep the Slate awake and nearby.",
        false);

    public static ConnectionStatus ForState(ConnectionState state)
    {
        return state switch
        {
            ConnectionState.NotConnected => NotConnected,
            ConnectionState.Scanning => Scanning,
            ConnectionState.Connecting => Connecting,
            ConnectionState.Authorizing => Authorizing,
            ConnectionState.Connected => Connected,
            ConnectionState.Live => Live,
            ConnectionState.Syncing => Syncing,
            ConnectionState.Reconnecting => Reconnecting,
            _ => NotConnected
        };
    }

    public static ConnectionStatus Failed(
        ConnectionFailureReason reason,
        bool hasUnsavedData = false)
    {
        var info = GetFailureInfo(reason);
        return new ConnectionStatus(
            ConnectionState.Failed,
            reason,
            info.Message,
            info.SuggestedAction,
            hasUnsavedData);
    }

    public static ConnectionFailureInfo GetFailureInfo(ConnectionFailureReason reason)
    {
        return reason switch
        {
            ConnectionFailureReason.BluetoothUnavailable => new(
                "Bluetooth is unavailable.",
                "Turn on Bluetooth and retry."),
            ConnectionFailureReason.PermissionDenied => new(
                "Bluetooth permission was denied.",
                "Allow Bluetooth access in Windows Settings."),
            ConnectionFailureReason.PadNotAdvertising => new(
                "Slate is not advertising.",
                "Wake the Slate and press its button, then retry."),
            ConnectionFailureReason.ConnectFailed => new(
                "Connection to the Slate failed.",
                "Wake the Slate, move closer, and retry."),
            ConnectionFailureReason.ServiceDiscoveryFailed => new(
                "Slate services could not be discovered.",
                "Reconnect the Slate and retry."),
            ConnectionFailureReason.CharacteristicMissing => new(
                "A required Slate service is missing.",
                "Reconnect; check device model/firmware if it persists."),
            ConnectionFailureReason.AuthorizationRequired => new(
                "Slate is waiting for user confirmation.",
                "Press the Slate button to authorize."),
            ConnectionFailureReason.AuthorizationTimeout => new(
                "Slate authorization timed out.",
                "Press the Slate button and retry."),
            ConnectionFailureReason.ModeSwitchFailed => new(
                "Could not switch the Slate mode.",
                "Reconnect the Slate and retry."),
            ConnectionFailureReason.WriteFailed => new(
                "Bluetooth write to the Slate failed.",
                "Move closer, wake the Slate, and reconnect."),
            ConnectionFailureReason.NotificationTimeout => new(
                "The Slate did not respond.",
                "Wake the Slate and retry."),
            ConnectionFailureReason.PadDisconnected => new(
                "Slate disconnected. Live points are retained locally.",
                "Save as a page, then reconnect when ready."),
            ConnectionFailureReason.DownloadTimeout => new(
                "File download timed out.",
                "Keep the Slate awake and retry; the file remains on the pad."),
            ConnectionFailureReason.CrcMismatch => new(
                "Downloaded file failed CRC verification.",
                "Retry the download; the file remains on the Slate."),
            ConnectionFailureReason.SyncFailed => new(
                "Page sync did not finish.",
                "Keep the Slate awake and retry."),
            ConnectionFailureReason.LocalSaveFailed => new(
                "Could not save the imported file locally.",
                "Check disk space and permissions; the file remains on the Slate."),
            ConnectionFailureReason.FileParseFailed => new(
                "The imported file was saved but could not be parsed.",
                "Keep the raw file; report the issue before deleting it from the Slate."),
            ConnectionFailureReason.UnsavedData => new(
                "Live points are not saved.",
                "Save as a page before leaving live mode."),
            _ => new("Slate connection error.", "Retry the connection.")
        };
    }
}

