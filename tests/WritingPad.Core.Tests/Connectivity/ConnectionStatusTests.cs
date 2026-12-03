using WritingPad.Core.Connectivity;

namespace WritingPad.Core.Tests.Connectivity;

public sealed class ConnectionStatusTests
{
    [Fact]
    public void ForState_ReportsConnectedStates()
    {
        Assert.False(ConnectionStatus.ForState(ConnectionState.NotConnected).IsConnected);
        Assert.False(ConnectionStatus.ForState(ConnectionState.Scanning).IsConnected);
        Assert.False(ConnectionStatus.ForState(ConnectionState.Connecting).IsConnected);
        Assert.False(ConnectionStatus.ForState(ConnectionState.Authorizing).IsConnected);
        Assert.True(ConnectionStatus.ForState(ConnectionState.Connected).IsConnected);
        Assert.True(ConnectionStatus.ForState(ConnectionState.Live).IsConnected);
        Assert.True(ConnectionStatus.ForState(ConnectionState.Syncing).IsConnected);
        Assert.False(ConnectionStatus.ForState(ConnectionState.Reconnecting).IsConnected);
        Assert.False(ConnectionStatus.ForState(ConnectionState.Failed).IsConnected);
    }

    [Theory]
    [InlineData(ConnectionFailureReason.BluetoothUnavailable)]
    [InlineData(ConnectionFailureReason.PermissionDenied)]
    [InlineData(ConnectionFailureReason.PadNotAdvertising)]
    [InlineData(ConnectionFailureReason.ConnectFailed)]
    [InlineData(ConnectionFailureReason.ServiceDiscoveryFailed)]
    [InlineData(ConnectionFailureReason.CharacteristicMissing)]
    [InlineData(ConnectionFailureReason.AuthorizationRequired)]
    [InlineData(ConnectionFailureReason.AuthorizationTimeout)]
    [InlineData(ConnectionFailureReason.ModeSwitchFailed)]
    [InlineData(ConnectionFailureReason.WriteFailed)]
    [InlineData(ConnectionFailureReason.NotificationTimeout)]
    [InlineData(ConnectionFailureReason.PadDisconnected)]
    [InlineData(ConnectionFailureReason.DownloadTimeout)]
    [InlineData(ConnectionFailureReason.CrcMismatch)]
    [InlineData(ConnectionFailureReason.SyncFailed)]
    [InlineData(ConnectionFailureReason.LocalSaveFailed)]
    [InlineData(ConnectionFailureReason.FileParseFailed)]
    [InlineData(ConnectionFailureReason.UnsavedData)]
    public void Failed_ProvidesUserMessageAndAction(ConnectionFailureReason reason)
    {
        var status = ConnectionStatus.Failed(reason);

        Assert.Equal(ConnectionState.Failed, status.State);
        Assert.Equal(reason, status.FailureReason);
        Assert.NotEmpty(status.Message);
        Assert.NotEmpty(status.SuggestedAction);
    }

    [Fact]
    public void Failed_PadDisconnectedPreservesUnsavedDataFlag()
    {
        var status = ConnectionStatus.Failed(ConnectionFailureReason.PadDisconnected, hasUnsavedData: true);

        Assert.True(status.HasUnsavedData);
        Assert.Contains("retained", status.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Save", status.SuggestedAction, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Failed_CrcMismatchKeepsFileOnPad()
    {
        var info = ConnectionStatus.GetFailureInfo(ConnectionFailureReason.CrcMismatch);

        Assert.Contains("CRC", info.Message);
        Assert.Contains("remains on the Slate", info.SuggestedAction);
    }

    [Fact]
    public void StateMachine_NotifiesTransitionsAndFailures()
    {
        var machine = new ConnectionStateMachine();
        var changes = new List<ConnectionStatus>();
        machine.Changed += changes.Add;

        machine.Transition(ConnectionState.Scanning);
        machine.Transition(ConnectionState.Connecting);
        machine.Transition(ConnectionState.Connected);
        machine.Fail(ConnectionFailureReason.PadDisconnected, hasUnsavedData: true);
        machine.Reset();

        Assert.Equal(5, changes.Count);
        Assert.Equal(ConnectionState.Scanning, changes[0].State);
        Assert.Equal(ConnectionState.Connected, changes[2].State);
        Assert.True(changes[3].HasUnsavedData);
        Assert.Equal(ConnectionState.NotConnected, changes[4].State);
    }
}

