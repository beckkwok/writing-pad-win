using System.Buffers.Binary;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Recorded;

public sealed class RecordedCompressionTests
{
    [Fact]
    public void Decompress_ReadsSingleAbsoluteBlock()
    {
        var file = new byte[4 + 1 + 8];
        BinaryPrimitives.WriteUInt32LittleEndian(file, RecordedCompression.VersionOld);
        file[4] = 0xFF;
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(5), 0x0102);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(7), 0x0304);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(9), 0x0506);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(11), 0x0708);

        var result = RecordedCompression.Decompress(file);

        Assert.Equal(RecordedCompression.VersionOld, result.Version);
        Assert.Equal(new byte[]
        {
            0x02, 0x01,
            0x04, 0x03,
            0x06, 0x05,
            0x08, 0x07
        }, result.Data);
    }

    [Fact]
    public void Decompress_RejectsUnknownVersion()
    {
        var file = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00 };

        Assert.Throws<InvalidDataException>(() => RecordedCompression.Decompress(file));
    }
}
