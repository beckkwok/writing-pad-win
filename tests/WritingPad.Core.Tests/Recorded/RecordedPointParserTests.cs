using WritingPad.Core.Recorded;

namespace WritingPad.Core.Tests.Recorded;

public sealed class RecordedPointParserTests
{
    [Fact]
    public void Parse010202_ReadsPointAndChunkEnd()
    {
        var data = new byte[]
        {
            0xFF, 0xFF, 0x01, 0x00, 0x02, 0x00, 0x03, 0x00,
            0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF
        };

        var page = RecordedPointParser.Parse(data, RecordedCompression.VersionOld, 0);

        Assert.Equal(2, page.Points.Count);
        Assert.Equal(1, page.StrokeCount);
        Assert.Equal(RecordedPointPhase.Begin, page.Points[0].Phase);
        Assert.Equal(1, page.Points[0].X);
        Assert.Equal(2, page.Points[0].Y);
        Assert.Equal(3, page.Points[0].Pressure);
        Assert.Equal(RecordedPointPhase.End, page.Points[1].Phase);
        Assert.Equal(5, page.Points[0].TimestampMilliseconds);
        Assert.Equal(10, page.Points[1].TimestampMilliseconds);
        Assert.Equal(5, page.StartTimestampMilliseconds);
        Assert.Equal(10, page.EndTimestampMilliseconds);
    }

    [Fact]
    public void Parse010202_DoesNotEmitChunkEndSentinelAsPoint()
    {
        var data = new byte[]
        {
            0xFF, 0xFF, 0x01, 0x00, 0x02, 0x00, 0x03, 0x00,
            0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
            0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF
        };

        var page = RecordedPointParser.Parse(data, RecordedCompression.VersionOld, 0);

        Assert.All(page.Points, point =>
        {
            Assert.False(point.X == ushort.MaxValue && point.Y == ushort.MaxValue && point.Pressure == ushort.MaxValue);
        });
        Assert.Equal(3, page.Points.Count);
        Assert.Equal(1, page.Points[^1].X);
        Assert.Equal(2, page.Points[^1].Y);
        Assert.Equal(3, page.Points[^1].Pressure);
    }

    [Fact]
    public void Parse010202_CountsLostPoints()
    {
        var data = new byte[]
        {
            0xFF, 0xDD, 0x00, 0x00, 0x00, 0x00, 0x03, 0x00,
            0xFF, 0xFF, 0x01, 0x00, 0x02, 0x00, 0x03, 0x00
        };

        var page = RecordedPointParser.Parse(data, RecordedCompression.VersionOld, 0);

        Assert.Equal(3, page.LostPointCount);
        Assert.Single(page.Points);
        Assert.Equal(20, page.Points[0].TimestampMilliseconds);
    }

    [Fact]
    public void Parse010202_RejectsInvalidMarker()
    {
        var data = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };

        Assert.Throws<InvalidDataException>(() =>
            RecordedPointParser.Parse(data, RecordedCompression.VersionOld, 0));
    }

    [Fact]
    public void Parse020102_ReadsDescriptorAndPoint()
    {
        var data = new byte[]
        {
            0xFA, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0xFF, 0xFF, 0x05, 0x00, 0x06, 0x00, 0x07, 0x00
        };

        var page = RecordedPointParser.Parse(data, RecordedCompression.VersionNew, 0);

        Assert.Single(page.Descriptors);
        Assert.Single(page.Points);
        Assert.Equal(RecordedPointPhase.Begin, page.Points[0].Phase);
        Assert.Equal(5, page.Points[0].TimestampMilliseconds);
        Assert.Equal(1, page.StrokeCount);
    }

    [Fact]
    public void Parse020102_RejectsInvalidMarker()
    {
        var data = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };

        Assert.Throws<InvalidDataException>(() =>
            RecordedPointParser.Parse(data, RecordedCompression.VersionNew, 0));
    }
}
