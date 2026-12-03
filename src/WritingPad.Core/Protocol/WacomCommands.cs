using System.Buffers.Binary;

namespace WritingPad.Core.Protocol;

public enum DeviceMode : byte
{
    Realtime = 0,
    FileTransfer = 1,
    Ready = 2
}

public static class WacomCommands
{
    public const byte TagAuthorize = 0xE7;
    public const byte TagCheckAuthorization = 0xE6;

    public static byte[] Authorize(ReadOnlySpan<byte> appId) => WithAppId(TagAuthorize, appId);

    public static byte[] CheckAuthorization(ReadOnlySpan<byte> appId) => WithAppId(TagCheckAuthorization, appId);

    public static byte[] GetDeviceId() => Fixed(0xBE, 0x00);

    public static byte[] GetElectronicSerialNumber() => Fixed(0xED, 0x00);

    public static byte[] GetDeviceName() => Fixed(0xBB, 0x00);

    public static byte[] GetDateTime() => Fixed(0xB6, 0x00);

    public static byte[] GetBatteryState() => Fixed(0xB9, 0x00);

    public static byte[] GetMode() => Fixed(0xE8, 0x00);

    public static byte[] GetFirmwareVersion() => [0xB7, 0x01];

    public static byte[] GetFilesCount() => Fixed(0xC1, 0x00);

    public static byte[] GetFileInfo() => Fixed(0xCC, 0x00);

    public static byte[] DownloadOldestFile() => Fixed(0xC3, 0x00);

    public static byte[] DeleteOldestFile() => Fixed(0xCA, 0x00);

    public static byte[] ResetToDefaults() => Fixed(0xE1, 0x00);

    public static byte[] FormatMemory() => Fixed(0xE2, 0x00);

    public static byte[] GetSupportedParameters() => FrameCodec.Encode(0x40, ReadOnlySpan<byte>.Empty);

    public static byte[] SwitchMode(DeviceMode mode)
    {
        Span<byte> payload = [(byte)mode];
        return FrameCodec.Encode(0xB1, payload);
    }

    public static byte[] GetParameter(ushort parameterId)
    {
        Span<byte> payload = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(payload, parameterId);
        return FrameCodec.Encode(0xEA, payload);
    }

    public static byte[] SetParameter(ushort parameterId, uint value)
    {
        Span<byte> payload = stackalloc byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(payload, parameterId);
        BinaryPrimitives.WriteUInt32LittleEndian(payload[2..], value);
        return FrameCodec.Encode(0xEC, payload);
    }

    public static byte[] ForceDisconnect(bool keepState) => Fixed(0xF0, keepState ? (byte)0x01 : (byte)0x00);

    private static byte[] WithAppId(byte tag, ReadOnlySpan<byte> appId)
    {
        if (appId.Length != 6)
        {
            throw new ArgumentException("The Wacom app ID must be exactly 6 bytes.", nameof(appId));
        }

        return FrameCodec.Encode(tag, appId);
    }

    private static byte[] Fixed(byte tag, byte payload)
    {
        Span<byte> data = [payload];
        return FrameCodec.Encode(tag, data);
    }
}
