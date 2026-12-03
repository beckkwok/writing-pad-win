using System.Buffers.Binary;

namespace WritingPad.Core.Recorded;

public sealed class RealTimePointDecoder
{
    private const ushort TIMESTAMP = 0xEEFF;
    private const ushort LOST_POINT = 0xDDDD;
    private const ushort CHUNK_END = 0xFFFF;

    private readonly bool _isHoverEnabled;
    private readonly int _firmwareComplianceLevel;
    private ushort _lastX;
    private ushort _lastY;
    private ushort _lastPressure;
    private bool _hasLast;
    private bool _newStroke = true;
    private RecordedPointPhase _lastPhase = RecordedPointPhase.None;
    private long _timestamp;
    private long _startTimestamp;

    public RealTimePointDecoder(int firmwareComplianceLevel, bool isHoverEnabled = false)
    {
        _firmwareComplianceLevel = firmwareComplianceLevel;
        _isHoverEnabled = isHoverEnabled;
    }

    public void Reset(long startTimestamp)
    {
        _lastX = 0;
        _lastY = 0;
        _lastPressure = 0;
        _hasLast = false;
        _newStroke = true;
        _lastPhase = RecordedPointPhase.None;
        _timestamp = startTimestamp;
        _startTimestamp = startTimestamp;
    }

    public void Process(
        ReadOnlySpan<byte> frame,
        List<RecordedPoint> points,
        List<RecordedPathDescriptor>? descriptors = null)
    {
        if (frame.Length < 2)
        {
            return;
        }

        var payloadLength = frame[1];
        if (frame.Length < 2 + payloadLength)
        {
            return;
        }

        var payload = frame.Slice(2, payloadLength);
        switch (frame[0])
        {
            case 0xA2:
                ProcessStart(payload, descriptors);
                break;
            case 0xA3:
                if (payload.Length >= 2)
                {
                    _timestamp += BinaryPrimitives.ReadUInt16LittleEndian(payload) * 5L;
                }
                break;
            case 0xA1:
                ProcessPoints(payload, points);
                break;
        }
    }

    private void ProcessStart(ReadOnlySpan<byte> payload, List<RecordedPathDescriptor>? descriptors)
    {
        if (_firmwareComplianceLevel >= 3 && payload.Length >= 7)
        {
            _timestamp = ReadUx48(payload);
            var penType = payload[6];
            descriptors?.Add(new RecordedPathDescriptor(_timestamp, penType, false));
            return;
        }

        if (payload.Length >= 4)
        {
            _timestamp = (BinaryPrimitives.ReadUInt16LittleEndian(payload[2..]) * 5L) + _startTimestamp;
            descriptors?.Add(new RecordedPathDescriptor(_timestamp, 0, false));
        }
    }

    private void ProcessPoints(ReadOnlySpan<byte> payload, List<RecordedPoint> points)
    {
        var offset = 0;
        while (offset + 6 <= payload.Length)
        {
            var x = BinaryPrimitives.ReadUInt16LittleEndian(payload[offset..]);
            var y = BinaryPrimitives.ReadUInt16LittleEndian(payload[(offset + 2)..]);
            var pressure = BinaryPrimitives.ReadUInt16LittleEndian(payload[(offset + 4)..]);
            offset += 6;

            if (x == TIMESTAMP)
            {
                continue;
            }

            if (x == LOST_POINT && y == LOST_POINT)
            {
                _timestamp += pressure * 5L;
                continue;
            }

            var chunkEnd = x == CHUNK_END && y == CHUNK_END && pressure == CHUNK_END;
            var phase = GetPhase(x, y, pressure, chunkEnd);
            if (_lastPhase == RecordedPointPhase.Move && phase == RecordedPointPhase.Hover)
            {
                phase = RecordedPointPhase.End;
            }

            if (phase == RecordedPointPhase.None)
            {
                continue;
            }

            if (phase == RecordedPointPhase.Hover && !_isHoverEnabled)
            {
                _newStroke = true;
                _lastPhase = phase;
                continue;
            }

            _timestamp += 5;
            if (phase == RecordedPointPhase.End)
            {
                if (_hasLast)
                {
                    points.Add(new RecordedPoint(_lastX, _lastY, _lastPressure, phase, _timestamp));
                }
            }
            else
            {
                points.Add(new RecordedPoint(x, y, pressure, phase, _timestamp));
            }

            _lastPhase = phase;
            if (phase is RecordedPointPhase.End or RecordedPointPhase.Hover)
            {
                _newStroke = true;
            }
            else
            {
                _newStroke = false;
                _lastX = x;
                _lastY = y;
                _lastPressure = pressure;
                _hasLast = true;
            }
        }
    }

    private RecordedPointPhase GetPhase(ushort x, ushort y, ushort pressure, bool chunkEnd)
    {
        if (pressure == 0)
        {
            return RecordedPointPhase.Hover;
        }

        if (chunkEnd && !_newStroke)
        {
            return RecordedPointPhase.End;
        }

        if (!chunkEnd && _newStroke)
        {
            return RecordedPointPhase.Begin;
        }

        return !chunkEnd ? RecordedPointPhase.Move : RecordedPointPhase.None;
    }

    private static long ReadUx48(ReadOnlySpan<byte> payload)
    {
        var seconds = BinaryPrimitives.ReadUInt32LittleEndian(payload);
        var milliseconds = BinaryPrimitives.ReadUInt16LittleEndian(payload[4..]);
        return (seconds * 1000L) + milliseconds;
    }
}

