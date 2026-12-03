namespace WritingPad.Core.Protocol;

public static class FrameCodec
{
    public const int HeaderLength = 2;
    public const int MaxPayloadLength = byte.MaxValue;

    public static byte[] Encode(byte tag, ReadOnlySpan<byte> payload)
    {
        if (payload.Length > MaxPayloadLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(payload),
                payload.Length,
                $"Payload exceeds the maximum of {MaxPayloadLength} bytes.");
        }

        var frame = new byte[HeaderLength + payload.Length];
        frame[0] = tag;
        frame[1] = (byte)payload.Length;
        payload.CopyTo(frame.AsSpan(HeaderLength));
        return frame;
    }

    public static bool TryDecode(ReadOnlySpan<byte> data, out ProtocolFrame frame, out string? error)
    {
        frame = default;
        error = null;

        if (data.Length < HeaderLength)
        {
            error = "Frame is shorter than the 2-byte header.";
            return false;
        }

        var payloadLength = data[1];
        if (data.Length != HeaderLength + payloadLength)
        {
            error = $"Frame length mismatch: header declares {payloadLength} payload bytes, but {data.Length - HeaderLength} bytes are present.";
            return false;
        }

        frame = new ProtocolFrame(data[0], data.Slice(HeaderLength, payloadLength).ToArray());
        return true;
    }

    public static ProtocolFrame Decode(ReadOnlySpan<byte> data)
    {
        if (!TryDecode(data, out var frame, out var error))
        {
            throw new FormatException(error);
        }

        return frame;
    }
}
