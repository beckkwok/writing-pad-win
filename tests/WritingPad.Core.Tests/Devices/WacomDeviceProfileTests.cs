using WritingPad.Core.Devices;

namespace WritingPad.Core.Tests.Devices;

public sealed class WacomDeviceProfileTests
{
    [Fact]
    public void ColumbiaConsumer_UsesExpectedFirmwareAndGeometry()
    {
        var profile = WacomDeviceProfile.ColumbiaConsumer;

        Assert.Equal(WacomDeviceFamily.ColumbiaConsumer, profile.Family);
        Assert.Equal(2, profile.FirmwareComplianceLevel);
        Assert.Equal(WacomFirmwareFamily.Fw010202, profile.Firmware);
        Assert.Equal(0.04f, profile.CoordinateScale);
        Assert.Equal(334, profile.PressureMin);
        Assert.Equal(2047, profile.PressureMax);
        Assert.Equal(26, profile.NameMaxLength);
    }

    [Fact]
    public void TryGet_ReturnsColumbiaConsumer()
    {
        var found = WacomDeviceProfile.TryGet(WacomDeviceFamily.ColumbiaConsumer, out var profile);

        Assert.True(found);
        Assert.Equal(WacomDeviceProfile.ColumbiaConsumer, profile);
    }

    [Fact]
    public void TryGet_RejectsUnimplementedFamily()
    {
        var found = WacomDeviceProfile.TryGet(WacomDeviceFamily.Viper, out _);

        Assert.False(found);
    }
}
