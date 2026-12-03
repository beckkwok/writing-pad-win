using WritingPad.Core.Protocol;

namespace WritingPad.Core.Tests.Protocol;

public sealed class WacomCommandsTests
{
    [Fact]
    public void Authorize_UsesTagLengthAndAppId()
    {
        byte[] appId = [0x01, 0x02, 0x03, 0x04, 0x05, 0x06];

        var frame = WacomCommands.Authorize(appId);

        Assert.Equal(new byte[]
        {
            0xE7, 0x06,
            0x01, 0x02, 0x03, 0x04, 0x05, 0x06
        }, frame);
    }

    [Fact]
    public void CheckAuthorization_UsesTagLengthAndAppId()
    {
        byte[] appId = [0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F];

        var frame = WacomCommands.CheckAuthorization(appId);

        Assert.Equal(new byte[]
        {
            0xE6, 0x06,
            0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F
        }, frame);
    }

    [Fact]
    public void Authorize_RejectsWrongAppIdLength()
    {
        Assert.Throws<ArgumentException>(() => WacomCommands.Authorize([0x01, 0x02]));
    }

    [Theory]
    [InlineData(nameof(WacomCommands.GetDeviceId), new byte[] { 0xBE, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.GetElectronicSerialNumber), new byte[] { 0xED, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.GetDeviceName), new byte[] { 0xBB, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.GetDateTime), new byte[] { 0xB6, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.GetBatteryState), new byte[] { 0xB9, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.GetMode), new byte[] { 0xE8, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.GetFilesCount), new byte[] { 0xC1, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.GetFileInfo), new byte[] { 0xCC, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.DownloadOldestFile), new byte[] { 0xC3, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.DeleteOldestFile), new byte[] { 0xCA, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.ResetToDefaults), new byte[] { 0xE1, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.FormatMemory), new byte[] { 0xE2, 0x01, 0x00 })]
    [InlineData(nameof(WacomCommands.GetFirmwareVersion), new byte[] { 0xB7, 0x01 })]
    public void FixedCommands_ReturnExpectedFrames(string commandName, byte[] expected)
    {
        var actual = commandName switch
        {
            nameof(WacomCommands.GetDeviceId) => WacomCommands.GetDeviceId(),
            nameof(WacomCommands.GetElectronicSerialNumber) => WacomCommands.GetElectronicSerialNumber(),
            nameof(WacomCommands.GetDeviceName) => WacomCommands.GetDeviceName(),
            nameof(WacomCommands.GetDateTime) => WacomCommands.GetDateTime(),
            nameof(WacomCommands.GetBatteryState) => WacomCommands.GetBatteryState(),
            nameof(WacomCommands.GetMode) => WacomCommands.GetMode(),
            nameof(WacomCommands.GetFilesCount) => WacomCommands.GetFilesCount(),
            nameof(WacomCommands.GetFileInfo) => WacomCommands.GetFileInfo(),
            nameof(WacomCommands.DownloadOldestFile) => WacomCommands.DownloadOldestFile(),
            nameof(WacomCommands.DeleteOldestFile) => WacomCommands.DeleteOldestFile(),
            nameof(WacomCommands.ResetToDefaults) => WacomCommands.ResetToDefaults(),
            nameof(WacomCommands.FormatMemory) => WacomCommands.FormatMemory(),
            nameof(WacomCommands.GetFirmwareVersion) => WacomCommands.GetFirmwareVersion(),
            _ => throw new ArgumentOutOfRangeException(nameof(commandName))
        };

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void SwitchMode_EncodesModeByte()
    {
        Assert.Equal(new byte[] { 0xB1, 0x01, 0x00 }, WacomCommands.SwitchMode(DeviceMode.Realtime));
        Assert.Equal(new byte[] { 0xB1, 0x01, 0x01 }, WacomCommands.SwitchMode(DeviceMode.FileTransfer));
        Assert.Equal(new byte[] { 0xB1, 0x01, 0x02 }, WacomCommands.SwitchMode(DeviceMode.Ready));
    }

    [Fact]
    public void GetParameter_EncodesLittleEndianParameterId()
    {
        Assert.Equal(new byte[] { 0xEA, 0x02, 0x04, 0x00 }, WacomCommands.GetParameter(4));
    }

    [Fact]
    public void SetParameter_EncodesParameterIdAndValue()
    {
        Assert.Equal(
            new byte[] { 0xEC, 0x06, 0x03, 0x00, 0x44, 0x33, 0x22, 0x11 },
            WacomCommands.SetParameter(3, 0x11223344));
    }

    [Fact]
    public void GetSupportedParameters_IsEmptyPayloadFrame()
    {
        Assert.Equal(new byte[] { 0x40, 0x00 }, WacomCommands.GetSupportedParameters());
    }

    [Fact]
    public void ForceDisconnect_EncodesKeepState()
    {
        Assert.Equal(new byte[] { 0xF0, 0x01, 0x00 }, WacomCommands.ForceDisconnect(false));
        Assert.Equal(new byte[] { 0xF0, 0x01, 0x01 }, WacomCommands.ForceDisconnect(true));
    }
}
