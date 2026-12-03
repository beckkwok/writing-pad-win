using System.Buffers.Binary;

namespace WritingPad.Core.Recorded;

public static class RecordedPointParser
{
    private const ushort TIMESTAMP = 0xEEFF;
    private const ushort LOST_POINT = 0xDDDD;
    private const ushort CHUNK_END = 0xFFFF;
    private const byte NEW_LAYER_MASK = 0x40;
    private const byte PEN_TYPE_MASK = 0x3F;

    public static RecordedPage Parse(ReadOnlySpan<byte> data, uint fileVersion, long fileTimestamp)
    {
        if (data.Length % 8 != 0)
        {
            throw new InvalidDataException($"Recorded data length {data.Length} is not a multiple of 8.");
        }

        return fileVersion switch
        {
            RecordedCompression.VersionOld => Parse010202(data, fileVersion, fileTimestamp),
            RecordedCompression.VersionNew => Parse020102(data, fileVersion, fileTimestamp),
            _ => throw new InvalidDataException($"Unsupported recorded file version 0x{fileVersion:X8}.")
        };
    }

    private static RecordedPage Parse010202(ReadOnlySpan<byte> data, uint version, long fileTimestamp)
    {
        var page = new RecordedPage { FileVersion = version };
        var offset = 0;
        var timestamp = 0L;
        var newStroke = true;
        var lastPhase = RecordedPointPhase.None;
        ushort lastX = 0;
        ushort lastY = 0;
        ushort lastPressure = 0;
        var hasLast = false;

        while (offset < data.Length)
        {
            if (data[offset] != 0xFF)
            {
                throw new InvalidDataException($"Invalid record marker 0x{data[offset]:X2} at offset {offset}.");
            }

            var subtype = data[offset + 1];
            switch (subtype)
            {
                case 0xDD:
                    var lost = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + 6)..]);
                    page.LostPointCount += lost;
                    timestamp += lost * 5L;
                    offset += 8;
                    break;

                case 0xFF:
                    var x = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + 2)..]);
                    var y = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + 4)..]);
                    var pressure = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + 6)..]);
                    timestamp += 5;

                    var phase = GetRecordedPhase(x, y, pressure, ref newStroke);
                    if (phase == RecordedPointPhase.Begin)
                    {
                        page.StrokeCount++;
                    }

                    if (phase == RecordedPointPhase.End && !hasLast)
                    {
                        newStroke = true;
                        lastPhase = phase;
                        offset += 8;
                        continue;
                    }

                    var emit = phase == RecordedPointPhase.End
                        ? new RecordedPoint(lastX, lastY, lastPressure, phase, timestamp)
                        : new RecordedPoint(x, y, pressure, phase, timestamp);
                    page.Points.Add(emit);
                    TrackTimestamp(page, timestamp);

                    lastPhase = phase;
                    offset += 8;
                    if (phase != RecordedPointPhase.End)
                    {
                        lastX = x;
                        lastY = y;
                        lastPressure = pressure;
                        hasLast = true;
                    }

                    break;

                case 0xEE:
                    var relative = BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 4)..]);
                    timestamp = fileTimestamp + relative;
                    page.Descriptors.Add(new RecordedPathDescriptor(timestamp, 0, false));
                    offset += 8;
                    break;

                default:
                    if (TIMESTAMP == BinaryPrimitives.ReadUInt16LittleEndian(data[offset..]))
                    {
                        throw new InvalidDataException("Unexpected timestamp marker in old recorded format.");
                    }

                    throw new InvalidDataException($"Unsupported old recorded record 0xFF 0x{subtype:X2} at offset {offset}.");
            }

            if (lastPhase == RecordedPointPhase.End)
            {
                newStroke = true;
            }
        }

        return page;
    }

    private static RecordedPage Parse020102(ReadOnlySpan<byte> data, uint version, long fileTimestamp)
    {
        var page = new RecordedPage { FileVersion = version };
        var offset = 0;
        var timestamp = 0L;
        var newStroke = true;
        var lastPhase = RecordedPointPhase.None;
        ushort lastX = 0;
        ushort lastY = 0;
        ushort lastPressure = 0;
        var hasLast = false;

        while (offset < data.Length)
        {
            var control = data[offset];
            switch (control)
            {
                case 0xDD:
                    if (data[offset + 1] != 0xDD)
                    {
                        throw new InvalidDataException($"Invalid lost-point marker at offset {offset}.");
                    }

                    var lost = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + 6)..]);
                    page.LostPointCount += lost;
                    timestamp += lost * 5L;
                    offset += 8;
                    break;

                case 0xFA:
                    var flags = data[offset + 1];
                    timestamp = ReadUx48(data[(offset + 2)..]);
                    var hasPointer = (flags & 0x80) != 0;
                    page.Descriptors.Add(new RecordedPathDescriptor(timestamp, flags, (flags & NEW_LAYER_MASK) != 0));
                    newStroke = true;
                    offset += hasPointer ? 16 : 8;
                    break;

                case 0xFF:
                    if (data[offset + 1] != 0xFF)
                    {
                        throw new InvalidDataException($"Invalid point marker at offset {offset}.");
                    }

                    var x = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + 2)..]);
                    var y = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + 4)..]);
                    var pressure = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + 6)..]);
                    timestamp += 5;

                    var phase = GetRecordedPhase(x, y, pressure, ref newStroke);
                    if (phase == RecordedPointPhase.Begin)
                    {
                        page.StrokeCount++;
                    }

                    if (phase == RecordedPointPhase.End && !hasLast)
                    {
                        newStroke = true;
                        lastPhase = phase;
                        offset += 8;
                        continue;
                    }

                    var emit = phase == RecordedPointPhase.End
                        ? new RecordedPoint(lastX, lastY, lastPressure, phase, timestamp)
                        : new RecordedPoint(x, y, pressure, phase, timestamp);
                    page.Points.Add(emit);
                    TrackTimestamp(page, timestamp);

                    lastPhase = phase;
                    offset += 8;
                    if (phase != RecordedPointPhase.End)
                    {
                        lastX = x;
                        lastY = y;
                        lastPressure = pressure;
                        hasLast = true;
                    }

                    break;

                default:
                    throw new InvalidDataException($"Unsupported new recorded record 0x{control:X2} at offset {offset}.");
            }

            if (lastPhase == RecordedPointPhase.End)
            {
                newStroke = true;
            }
        }

        return page;
    }

    private static RecordedPointPhase GetRecordedPhase(ushort x, ushort y, ushort pressure, ref bool newStroke)
    {
        var chunkEnd = x == CHUNK_END && y == CHUNK_END && pressure == CHUNK_END;
        if (pressure == 0)
        {
            return RecordedPointPhase.Hover;
        }

        if (chunkEnd)
        {
            return RecordedPointPhase.End;
        }

        if (newStroke)
        {
            newStroke = false;
            return RecordedPointPhase.Begin;
        }

        return RecordedPointPhase.Move;
    }

    private static long ReadUx48(ReadOnlySpan<byte> data)
    {
        var seconds = BinaryPrimitives.ReadUInt32LittleEndian(data);
        var milliseconds = BinaryPrimitives.ReadUInt16LittleEndian(data[4..]);
        return (seconds * 1000L) + milliseconds;
    }

    private static void TrackTimestamp(RecordedPage page, long timestamp)
    {
        if (page.StartTimestampMilliseconds == 0 || timestamp < page.StartTimestampMilliseconds)
        {
            page.StartTimestampMilliseconds = timestamp;
        }

        if (timestamp > page.EndTimestampMilliseconds)
        {
            page.EndTimestampMilliseconds = timestamp;
        }
    }
}
