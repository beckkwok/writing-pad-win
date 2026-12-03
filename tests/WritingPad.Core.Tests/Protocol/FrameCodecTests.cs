using WritingPad.Core.Protocol;

namespace WritingPad.Core.Tests.Protocol;

public sealed class FrameCodecTests
{
    [Fact]
    public void Encode_And_Decode_RoundTrips()
    {
        byte[] payload = [0x01, 0x02, 0x03, 0x04, 0x05, 0x06];

        var encoded = FrameCodec.Encode(0xE7, payload);
        var decoded = FrameCodec.Decode(encoded);

        Assert.Equal(0xE7, decoded.Tag);
        Assert.Equal(payload, decoded.Payload);
    }

    [Fact]
    public void Encode_WritesHeaderAndPayload()
    {
        var encoded = FrameCodec.Encode(0xC1, [0x00]);

        Assert.Equal(new byte[] { 0xC1, 0x01, 0x00 }, encoded);
    }

    [Fact]
    public void TryDecode_RejectsShortFrame()
    {
        var ok = FrameCodec.TryDecode([0x01], out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void TryDecode_RejectsLengthMismatch()
    {
        var ok = FrameCodec.TryDecode([0x01, 0x02, 0x03], out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void Encode_RejectsPayloadOver255Bytes()
    {
        var payload = new byte[256];

        Assert.Throws<ArgumentOutOfRangeException>(() => FrameCodec.Encode(0x01, payload));
    }
}
