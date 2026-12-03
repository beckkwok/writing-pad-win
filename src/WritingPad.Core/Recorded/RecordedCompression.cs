using System.Buffers.Binary;

namespace WritingPad.Core.Recorded;

public readonly record struct DecompressedRecordedFile(uint Version, byte[] Data);

public static class RecordedCompression
{
    public const uint VersionOld = 0x74623862;
    public const uint VersionNew = 0x65698267;

    public static bool IsSupportedVersion(uint version)
    {
        return version is VersionOld or VersionNew;
    }

    public static DecompressedRecordedFile Decompress(ReadOnlySpan<byte> compressed)
    {
        if (compressed.Length < 4)
        {
            throw new InvalidDataException("Recorded file is shorter than the 4-byte version header.");
        }

        var version = BinaryPrimitives.ReadUInt32LittleEndian(compressed);
        var start = version switch
        {
            VersionOld => 4,
            VersionNew => 16,
            _ => throw new InvalidDataException($"Unsupported recorded file version 0x{version:X8}.")
        };

        if (start >= compressed.Length)
        {
            throw new InvalidDataException("Recorded file has no compressed payload.");
        }

        var work = new short[12];
        var predict = new int[4];
        var selectors = new int[4];
        var output = new MemoryStream(Math.Max(64, compressed.Length * 2));
        var t0 = 0;
        var t1 = 4;
        var t2 = 8;
        var offset = start;

        while (offset < compressed.Length)
        {
            var control = compressed[offset++];
            selectors[0] = control & 0x03;
            selectors[1] = (control >> 2) & 0x03;
            selectors[2] = (control >> 4) & 0x03;
            selectors[3] = (control >> 6) & 0x03;

            for (var channel = 0; channel < 4; channel++)
            {
                var previous = work[t1 + channel] & 0xFFFF;
                var beforePrevious = work[t2 + channel] & 0xFFFF;
                predict[channel] = (previous * 2) - beforePrevious;
            }

            for (var channel = 0; channel < 4; channel++)
            {
                switch (selectors[channel])
                {
                    case 0:
                    case 1:
                        work[t0 + channel] = unchecked((short)predict[channel]);
                        break;
                    case 2:
                        if (offset >= compressed.Length)
                        {
                            throw new InvalidDataException("Truncated 8-bit delta in recorded file.");
                        }

                        work[t0 + channel] = unchecked((short)(predict[channel] + (sbyte)compressed[offset++]));
                        break;
                    case 3:
                        if (offset + 2 > compressed.Length)
                        {
                            throw new InvalidDataException("Truncated 16-bit value in recorded file.");
                        }

                        var value = BinaryPrimitives.ReadInt16LittleEndian(compressed[offset..]);
                        offset += 2;
                        work[t0 + channel] = value;
                        work[t1 + channel] = value;
                        work[t2 + channel] = value;
                        break;
                }
            }

            for (var channel = 0; channel < 4; channel++)
            {
                var value = work[t0 + channel];
                output.WriteByte((byte)(value & 0xFF));
                output.WriteByte((byte)((value >> 8) & 0xFF));
            }

            var next = t2;
            t2 = t1;
            t1 = t0;
            t0 = next;
        }

        return new DecompressedRecordedFile(version, output.ToArray());
    }
}
