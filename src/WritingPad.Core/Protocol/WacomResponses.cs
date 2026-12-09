using System.Buffers.Binary;
using System.Text;

namespace WritingPad.Core.Protocol;

public readonly record struct FileInfo(uint Size, DateTimeOffset Timestamp);

public readonly record struct UploadEnded(uint Crc32);

public readonly record struct ParameterValue(ushort ParameterId, uint Value);

public readonly record struct BatteryReading(byte Level, bool? IsCharging);

public static class WacomResponses
{
    public const byte TagAckNack = 0xB3;
    public const byte TagDeviceName = 0xBC;
    public const byte TagFirmwareVersion = 0xB8;
    public const byte TagParameterValue = 0xEB;
    public const byte TagFileCount = 0xC2;
    public const byte TagFileInfo = 0xCF;
    public const byte TagFileUpload = 0xC8;
    public const byte TagBatteryState = 0xBA;
    public const byte TagBatteryEvent = 0xF1;

    public static bool TryParseDeviceName(ReadOnlySpan<byte> frame, out string name)
    {
        name = string.Empty;
        if (frame.Length < 3 || frame[0] != TagDeviceName || frame[1] != frame.Length - 2)
        {
            return false;
        }

        name = Encoding.UTF8.GetString(frame[2..]).TrimEnd('\0', '\r', '\n');
        return true;
    }

    public static bool TryGetFirmwareVersionPayload(ReadOnlySpan<byte> frame, out byte[] payload)
    {
        payload = [];
        if (frame.Length < 3 || frame[0] != TagFirmwareVersion || frame[1] != frame.Length - 2)
        {
            return false;
        }

        payload = frame[2..].ToArray();
        return true;
    }

    public static bool TryParseParameterValue(ReadOnlySpan<byte> frame, out ParameterValue value)
    {
        value = default;
        if (frame.Length != 8 || frame[0] != TagParameterValue || frame[1] != 0x06)
        {
            return false;
        }

        value = new ParameterValue(
            BinaryPrimitives.ReadUInt16LittleEndian(frame[2..4]),
            BinaryPrimitives.ReadUInt32LittleEndian(frame[4..8]));
        return true;
    }

    public static bool TryParseBatteryState(ReadOnlySpan<byte> frame, out BatteryReading reading)
    {
        reading = default;
        if (frame.Length < 3)
        {
            return false;
        }

        if (frame[0] == TagBatteryEvent)
        {
            if (frame.Length != 4 || frame[1] != 0x02 || frame[2] > 100)
            {
                return false;
            }

            reading = new BatteryReading(frame[2], frame[3] != 0);
            return true;
        }

        if (frame[0] != TagBatteryState || frame[1] != frame.Length - 2)
        {
            return false;
        }

        if (frame[1] is < 1 or > 2 || frame[2] > 100)
        {
            return false;
        }

        reading = new BatteryReading(
            frame[2],
            frame[1] == 0x02 ? frame[3] != 0 : null);
        return true;
    }

    public static bool IsAck(ReadOnlySpan<byte> frame)
    {
        return frame.Length == 3
            && frame[0] == TagAckNack
            && frame[1] == 0x01
            && frame[2] == 0x00;
    }

    public static bool TryGetNackCode(ReadOnlySpan<byte> frame, out byte code)
    {
        code = 0;
        if (frame.Length != 3 || frame[0] != TagAckNack || frame[1] != 0x01 || frame[2] == 0x00)
        {
            return false;
        }

        code = frame[2];
        return true;
    }

    public static bool TryParseFileCount(ReadOnlySpan<byte> frame, out ushort count)
    {
        count = 0;
        if (frame.Length != 4 || frame[0] != TagFileCount || frame[1] != 0x02)
        {
            return false;
        }

        count = BinaryPrimitives.ReadUInt16LittleEndian(frame[2..]);
        return true;
    }

    public static bool TryParseFileInfo(ReadOnlySpan<byte> frame, out FileInfo info)
    {
        info = default;
        if (frame.Length != 12 || frame[0] != TagFileInfo || frame[1] != 0x0A)
        {
            return false;
        }

        var size = BinaryPrimitives.ReadUInt32LittleEndian(frame[2..6]);
        var timestamp = ReadBcdTimestamp(frame[6..12]);
        info = new FileInfo(size, timestamp);
        return true;
    }

    public static bool TryParseUploadStarted(ReadOnlySpan<byte> frame)
    {
        return frame.Length == 3
            && frame[0] == TagFileUpload
            && frame[1] == 0x01
            && frame[2] == 0xBE;
    }

    public static bool TryParseUploadEnded(ReadOnlySpan<byte> frame, out UploadEnded ended)
    {
        ended = default;
        if (frame.Length != 7 || frame[0] != TagFileUpload || frame[1] != 0x05 || frame[2] != 0xED)
        {
            return false;
        }

        ended = new UploadEnded(BinaryPrimitives.ReadUInt32LittleEndian(frame[3..7]));
        return true;
    }

    private static DateTimeOffset ReadBcdTimestamp(ReadOnlySpan<byte> bcd)
    {
        var year = 2000 + FromBcd(bcd[0]);
        var month = FromBcd(bcd[1]);
        var day = FromBcd(bcd[2]);
        var hour = FromBcd(bcd[3]);
        var minute = FromBcd(bcd[4]);
        var second = FromBcd(bcd[5]);

        return new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.Zero);
    }

    private static int FromBcd(byte value)
    {
        return ((value >> 4) * 10) + (value & 0x0F);
    }
}
