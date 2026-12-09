using WritingPad.Core.Protocol;

namespace WritingPad.Core.Tests.Protocol;

public sealed class WacomResponsesTests
{
    [Fact]
    public void IsAck_RecognizesAckFrame()
    {
        Assert.True(WacomResponses.IsAck([0xB3, 0x01, 0x00]));
        Assert.False(WacomResponses.IsAck([0xB3, 0x01, 0x01]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(6)]
    [InlineData(7)]
    public void TryGetNackCode_RecognizesNackFrame(byte code)
    {
        var found = WacomResponses.TryGetNackCode([0xB3, 0x01, code], out var actual);

        Assert.True(found);
        Assert.Equal(code, actual);
    }

    [Theory]
    [InlineData(new byte[] { 0xBA, 0x02, 0x4C, 0x00 }, 76, false)]
    [InlineData(new byte[] { 0xBA, 0x02, 0x4C, 0x01 }, 76, true)]
    [InlineData(new byte[] { 0xBA, 0x01, 0x55 }, 85, null)]
    public void TryParseBatteryState_ReadsLevelAndCharging(byte[] frame, byte level, bool? charging)
    {
        var found = WacomResponses.TryParseBatteryState(frame, out var reading);

        Assert.True(found);
        Assert.Equal(level, reading.Level);
        Assert.Equal(charging, reading.IsCharging);
    }

    [Fact]
    public void TryParseBatteryState_ReadsBatteryEvent()
    {
        var found = WacomResponses.TryParseBatteryState([0xF1, 0x02, 0x1F, 0x01], out var reading);

        Assert.True(found);
        Assert.Equal(31, reading.Level);
        Assert.True(reading.IsCharging);
    }

    [Fact]
    public void TryParseBatteryState_RejectsMalformedFrames()
    {
        Assert.False(WacomResponses.TryParseBatteryState([0xBA, 0x02, 0x65, 0x00], out _));
        Assert.False(WacomResponses.TryParseBatteryState([0xBA, 0x03, 0x4C, 0x00], out _));
    }

    [Fact]
    public void TryParseFileCount_ReadsLittleEndianCount()
    {
        var found = WacomResponses.TryParseFileCount([0xC2, 0x02, 0x34, 0x12], out var count);

        Assert.True(found);
        Assert.Equal(0x1234, count);
    }

    [Fact]
    public void TryParseFileInfo_ReadsSizeAndBcdTimestamp()
    {
        var frame = new byte[]
        {
            0xCF, 0x0A,
            0x78, 0x56, 0x34, 0x12,
            0x24, 0x12, 0x02, 0x13, 0x45, 0x59
        };

        var found = WacomResponses.TryParseFileInfo(frame, out var info);

        Assert.True(found);
        Assert.Equal(0x12345678u, info.Size);
        Assert.Equal(new DateTimeOffset(2024, 12, 2, 13, 45, 59, TimeSpan.Zero), info.Timestamp);
    }

    [Fact]
    public void TryParseUploadStarted_RecognizesStartFrame()
    {
        Assert.True(WacomResponses.TryParseUploadStarted([0xC8, 0x01, 0xBE]));
    }

    [Fact]
    public void TryParseUploadEnded_ReadsCrc32()
    {
        var found = WacomResponses.TryParseUploadEnded(
            [0xC8, 0x05, 0xED, 0xEF, 0xBE, 0xAD, 0xDE],
            out var ended);

        Assert.True(found);
        Assert.Equal(0xDEADBEEFu, ended.Crc32);
    }

    [Fact]
    public void TryParseFileInfo_RejectsWrongLength()
    {
        Assert.False(WacomResponses.TryParseFileInfo([0xCF, 0x0A, 0x00], out _));
    }

    [Fact]
    public void TryParseDeviceName_ReadsUtf8Name()
    {
        var frame = new byte[] { 0xBC, 0x04, (byte)'T', (byte)'e', (byte)'s', (byte)'t' };

        var found = WacomResponses.TryParseDeviceName(frame, out var name);

        Assert.True(found);
        Assert.Equal("Test", name);
    }

    [Fact]
    public void TryGetFirmwareVersionPayload_ReadsRawBytes()
    {
        var frame = new byte[] { 0xB8, 0x03, 0x00, 0x0B, 0x01 };

        var found = WacomResponses.TryGetFirmwareVersionPayload(frame, out var payload);

        Assert.True(found);
        Assert.Equal(new byte[] { 0x00, 0x0B, 0x01 }, payload);
    }

    [Fact]
    public void TryParseParameterValue_ReadsIdAndValue()
    {
        var frame = new byte[]
        {
            0xEB, 0x06,
            0x03, 0x00,
            0x44, 0x33, 0x22, 0x11
        };

        var found = WacomResponses.TryParseParameterValue(frame, out var value);

        Assert.True(found);
        Assert.Equal(3, value.ParameterId);
        Assert.Equal(0x11223344u, value.Value);
    }
}
