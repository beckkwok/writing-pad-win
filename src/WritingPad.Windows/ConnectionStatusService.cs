using WritingPad.Core.Connectivity;

namespace WritingPad_Windows;

internal sealed class ConnectionStatusService
{
    private readonly ConnectionStateMachine _machine = new();

    public static ConnectionStatusService Current { get; } = new();

    public ConnectionStatus Status => _machine.Current;

    public event Action<ConnectionStatus>? Changed
    {
        add => _machine.Changed += value;
        remove => _machine.Changed -= value;
    }

    public void Set(ConnectionStatus status)
    {
        _machine.Set(status);
    }

    public void SetState(ConnectionState state)
    {
        _machine.Transition(state);
    }

    public void Fail(ConnectionFailureReason reason, bool hasUnsavedData = false)
    {
        _machine.Fail(reason, hasUnsavedData);
    }

    public void Reset()
    {
        _machine.Reset();
    }
}
