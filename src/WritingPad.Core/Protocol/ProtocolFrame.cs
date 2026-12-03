namespace WritingPad.Core.Protocol;

public readonly record struct ProtocolFrame(byte Tag, byte[] Payload)
{
    public int PayloadLength => Payload.Length;

    public byte[] ToArray() => FrameCodec.Encode(Tag, Payload);
}
