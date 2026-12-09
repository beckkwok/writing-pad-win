using WritingPad.Core.Protocol;

namespace WritingPad_Windows;

internal sealed class BatteryStatusService
{
    public static BatteryStatusService Current { get; } = new();

    public BatteryReading? Reading { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public event Action? Changed;

    public void Set(BatteryReading? reading)
    {
        Reading = reading;
        UpdatedAt = reading is null ? null : DateTimeOffset.UtcNow;
        Changed?.Invoke();
    }
}
