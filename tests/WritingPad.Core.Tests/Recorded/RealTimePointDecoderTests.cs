using System.Buffers.Binary;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Recorded;

public sealed class RealTimePointDecoderTests
{
    [Fact]
    public void Process_ReadsPointChunk()
    {
        var decoder = new RealTimePointDecoder(firmwareComplianceLevel: 2);
        decoder.Reset(0);
        var points = new List<RecordedPoint>();

        decoder.Process(PointFrame(1, 2, 3), points);

        var point = Assert.Single(points);
        Assert.Equal(1, point.X);
        Assert.Equal(2, point.Y);
        Assert.Equal(3, point.Pressure);
        Assert.Equal(RecordedPointPhase.Begin, point.Phase);
        Assert.Equal(5, point.TimestampMilliseconds);
    }

    [Fact]
    public void Process_EmitsEndFromChunkEnd()
    {
        var decoder = new RealTimePointDecoder(firmwareComplianceLevel: 2);
        decoder.Reset(0);
        var points = new List<RecordedPoint>();

        decoder.Process(PointFrame(1, 2, 3), points);
        decoder.Process(PointFrame(0xFFFF, 0xFFFF, 0xFFFF), points);

        Assert.Equal(2, points.Count);
        Assert.Equal(RecordedPointPhase.End, points[1].Phase);
        Assert.Equal(1, points[1].X);
        Assert.Equal(2, points[1].Y);
        Assert.Equal(3, points[1].Pressure);
    }

    [Fact]
    public void Process_LostPointsAdvanceTimestamp()
    {
        var decoder = new RealTimePointDecoder(firmwareComplianceLevel: 2);
        decoder.Reset(0);
        var points = new List<RecordedPoint>();

        decoder.Process(LostFrame(3), points);
        decoder.Process(PointFrame(1, 2, 3), points);

        Assert.Equal(20, Assert.Single(points).TimestampMilliseconds);
    }

    [Fact]
    public void Process_StartPacketUsesCompliance2Timestamp()
    {
        var decoder = new RealTimePointDecoder(firmwareComplianceLevel: 2);
        decoder.Reset(1000);
        var points = new List<RecordedPoint>();
        var descriptors = new List<RecordedPathDescriptor>();

        decoder.Process(StartFrame(3), points, descriptors);
        decoder.Process(PointFrame(1, 2, 3), points);

        Assert.Equal(1020, Assert.Single(points).TimestampMilliseconds);
        Assert.Single(descriptors);
    }

    private static byte[] PointFrame(ushort x, ushort y, ushort pressure)
    {
        var frame = new byte[8];
        frame[0] = 0xA1;
        frame[1] = 0x06;
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2), x);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(4), y);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(6), pressure);
        return frame;
    }

    private static byte[] LostFrame(ushort count)
    {
        var frame = new byte[8];
        frame[0] = 0xA1;
        frame[1] = 0x06;
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2), 0xDDDD);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(4), 0xDDDD);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(6), count);
        return frame;
    }

    private static byte[] StartFrame(ushort count)
    {
        var frame = new byte[6];
        frame[0] = 0xA2;
        frame[1] = 0x04;
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(4), count);
        return frame;
    }
}
