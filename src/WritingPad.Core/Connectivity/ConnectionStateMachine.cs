namespace WritingPad.Core.Connectivity;

public sealed class ConnectionStateMachine
{
    public ConnectionStatus Current { get; private set; } = ConnectionStatus.NotConnected;

    public event Action<ConnectionStatus>? Changed;

    public void Set(ConnectionStatus status)
    {
        Current = status;
        Changed?.Invoke(status);
    }

    public void Transition(ConnectionState state)
    {
        Set(ConnectionStatus.ForState(state));
    }

    public void Fail(ConnectionFailureReason reason, bool hasUnsavedData = false)
    {
        Set(ConnectionStatus.Failed(reason, hasUnsavedData));
    }

    public void Reset()
    {
        Set(ConnectionStatus.NotConnected);
    }
}
