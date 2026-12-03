namespace WritingPad.Core.Devices;

public enum WacomFirmwareFamily
{
    Fw000100,
    Fw010202,
    Fw020102,
    Fw020103
}

public sealed record WacomDeviceProfile(
    WacomDeviceFamily Family,
    int FirmwareComplianceLevel,
    WacomFirmwareFamily Firmware,
    float CoordinateScale,
    ushort PressureMin,
    ushort PressureMax,
    int NameMaxLength)
{
    public static WacomDeviceProfile ColumbiaConsumer { get; } = new(
        WacomDeviceFamily.ColumbiaConsumer,
        FirmwareComplianceLevel: 2,
        WacomFirmwareFamily.Fw010202,
        CoordinateScale: 0.04f,
        PressureMin: 334,
        PressureMax: 2047,
        NameMaxLength: 26);

    public static bool TryGet(WacomDeviceFamily family, out WacomDeviceProfile profile)
    {
        if (family == WacomDeviceFamily.ColumbiaConsumer)
        {
            profile = ColumbiaConsumer;
            return true;
        }

        profile = null!;
        return false;
    }
}
