using System.Text;
using WritingPad.Core.Devices;

namespace WritingPad.Core.Tests.Devices;

public sealed class WacomAdvertisementTests
{
    [Theory]
    [InlineData("UG-DIS", WacomDeviceFamily.Discovery, WacomAdvertisementState.UserConfirmation)]
    [InlineData("UG-DIS.sa", WacomDeviceFamily.Discovery, WacomAdvertisementState.DataSessionReady)]
    [InlineData("MB-DIS", WacomDeviceFamily.MontBlanc, WacomAdvertisementState.UserConfirmation)]
    [InlineData("MB-DIS.sa", WacomDeviceFamily.MontBlanc, WacomAdvertisementState.DataSessionReady)]
    [InlineData("UG-CLR", WacomDeviceFamily.ColumbiaConsumer, WacomAdvertisementState.UserConfirmation)]
    [InlineData("UG-CLR.sa", WacomDeviceFamily.ColumbiaConsumer, WacomAdvertisementState.DataSessionReady)]
    [InlineData("UG-CAT", WacomDeviceFamily.ColumbiaCreative, WacomAdvertisementState.UserConfirmation)]
    [InlineData("UG-CAT.sa", WacomDeviceFamily.ColumbiaCreative, WacomAdvertisementState.DataSessionReady)]
    [InlineData("WA-VIP", WacomDeviceFamily.Viper, WacomAdvertisementState.UserConfirmation)]
    [InlineData("WA-VIP.SI", WacomDeviceFamily.Viper, WacomAdvertisementState.DataSessionReady)]
    [InlineData("WA-BBR", WacomDeviceFamily.Barbera, WacomAdvertisementState.UserConfirmation)]
    [InlineData("WA-BBR.SI", WacomDeviceFamily.Barbera, WacomAdvertisementState.DataSessionReady)]
    public void TryMatch_RecognizesKnownPrefixes(
        string text,
        WacomDeviceFamily family,
        WacomAdvertisementState state)
    {
        var data = Encoding.ASCII.GetBytes(text);

        var matched = WacomAdvertisement.TryMatch(data, out var match);

        Assert.True(matched);
        Assert.Equal(family, match.Family);
        Assert.Equal(state, match.State);
    }

    [Fact]
    public void TryMatch_RejectsUnknownPrefix()
    {
        var matched = WacomAdvertisement.TryMatch(Encoding.ASCII.GetBytes("UNKNOWN"), out _);

        Assert.False(matched);
    }

    [Fact]
    public void TryMatch_RejectsTrailingBytes()
    {
        var matched = WacomAdvertisement.TryMatch(Encoding.ASCII.GetBytes("WA-VIP.SI\x00"), out _);

        Assert.False(matched);
    }
}
