namespace WritingPad.Core.Recorded;

public static class RecordedFileDecoder
{
    public static RecordedPage Decode(ReadOnlySpan<byte> file, long fileTimestamp)
    {
        var decompressed = RecordedCompression.Decompress(file);
        return RecordedPointParser.Parse(decompressed.Data, decompressed.Version, fileTimestamp);
    }
}
