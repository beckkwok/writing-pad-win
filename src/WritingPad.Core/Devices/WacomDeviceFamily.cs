namespace WritingPad.Core.Devices;

public enum WacomDeviceFamily
{
    Discovery,
    MontBlanc,
    ColumbiaConsumer,
    ColumbiaCreative,
    Viper,
    Barbera
}

public enum WacomAdvertisementState
{
    UserConfirmation,
    DataSessionReady
}

public readonly record struct WacomAdvertisementMatch(
    WacomDeviceFamily Family,
    WacomAdvertisementState State);
