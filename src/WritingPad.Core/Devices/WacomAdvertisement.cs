using System.Text;

namespace WritingPad.Core.Devices;

public static class WacomAdvertisement
{
    private static readonly AdvertisementPrefix[] Prefixes =
    [
        new("UG-DIS", WacomDeviceFamily.Discovery, WacomAdvertisementState.UserConfirmation),
        new("UG-DIS.sa", WacomDeviceFamily.Discovery, WacomAdvertisementState.DataSessionReady),
        new("MB-DIS", WacomDeviceFamily.MontBlanc, WacomAdvertisementState.UserConfirmation),
        new("MB-DIS.sa", WacomDeviceFamily.MontBlanc, WacomAdvertisementState.DataSessionReady),
        new("UG-CLR", WacomDeviceFamily.ColumbiaConsumer, WacomAdvertisementState.UserConfirmation),
        new("UG-CLR.sa", WacomDeviceFamily.ColumbiaConsumer, WacomAdvertisementState.DataSessionReady),
        new("UG-CAT", WacomDeviceFamily.ColumbiaCreative, WacomAdvertisementState.UserConfirmation),
        new("UG-CAT.sa", WacomDeviceFamily.ColumbiaCreative, WacomAdvertisementState.DataSessionReady),
        new("WA-VIP", WacomDeviceFamily.Viper, WacomAdvertisementState.UserConfirmation),
        new("WA-VIP.SI", WacomDeviceFamily.Viper, WacomAdvertisementState.DataSessionReady),
        new("WA-BBR", WacomDeviceFamily.Barbera, WacomAdvertisementState.UserConfirmation),
        new("WA-BBR.SI", WacomDeviceFamily.Barbera, WacomAdvertisementState.DataSessionReady)
    ];

    public static bool TryMatch(ReadOnlySpan<byte> manufacturerData, out WacomAdvertisementMatch match)
    {
        foreach (var prefix in Prefixes)
        {
            if (manufacturerData.SequenceEqual(prefix.Value))
            {
                match = new WacomAdvertisementMatch(prefix.Family, prefix.State);
                return true;
            }
        }

        match = default;
        return false;
    }

    private sealed record AdvertisementPrefix(
        string Text,
        WacomDeviceFamily Family,
        WacomAdvertisementState State)
    {
        public byte[] Value { get; } = Encoding.ASCII.GetBytes(Text);
    }
}
