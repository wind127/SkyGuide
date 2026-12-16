namespace SkyGuide.Core;

/// <summary>A small thumbnail in RAM. Local tile changes count even on a large static window.</summary>
public sealed class FrameSignal
{
    private const int Cell = 8;
    private readonly byte[] _samples;
    private readonly int _width, _height, _columns, _rows;

    public FrameSignal(ReadOnlySpan<byte> bgra, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > bgra.Length / 4)
            throw new ArgumentException("Expected tightly packed BGRA pixels.", nameof(bgra));
        _width = width;
        _height = height;
        // Sample about every ten physical pixels, retaining the same spacing on 4K displays.
        _columns = Math.Clamp((width + 79) / 80, 20, 48) * Cell;
        _rows = Math.Clamp((height + 79) / 80, 12, 27) * Cell;
        _samples = GC.AllocateUninitializedArray<byte>(_columns * _rows * 3);
        for (var y = 0; y < _rows; y++)
        {
            int row = (int)((y + .5) * height / _rows) * width;
            for (var x = 0; x < _columns; x++)
            {
                int index = (row + (int)((x + .5) * width / _columns)) * 4;
                int offset = (y * _columns + x) * 3;
                _samples[offset] = bgra[index];
                _samples[offset + 1] = bgra[index + 1];
                _samples[offset + 2] = bgra[index + 2];
            }
        }
    }

    public bool IsDifferent(FrameSignal other)
    {
        if (_width != other._width || _height != other._height) return true;
        int count = 0;
        // Every sample belongs to four overlapping tiles. A switch can straddle a tile edge.
        int stride = _columns / Cell + 1;
        Span<byte> tiles = stackalloc byte[stride * (_rows / Cell + 1)];
        tiles.Clear();
        for (var i = 0; i < _samples.Length; i += 3)
        {
            // Compare channels, not just brightness. Checked and unchecked colors can be isoluminant.
            int delta = Math.Abs(_samples[i] - other._samples[i]) +
                Math.Abs(_samples[i + 1] - other._samples[i + 1]) +
                Math.Abs(_samples[i + 2] - other._samples[i + 2]);
            if (delta < 72) continue;
            int p = i / 3;
            int tile = p / _columns / Cell * stride + p % _columns / Cell;
            if (++count >= 48 || ++tiles[tile] >= 6 || ++tiles[tile + 1] >= 6 ||
                ++tiles[tile + stride] >= 6 || ++tiles[tile + stride + 1] >= 6) return true;
        }
        return false;
    }
}

public enum FrameDecision { Ignore, Changed, Analyze }

/// <summary>Wait for a settled picture, coalesce bursts and space analyses.</summary>
public sealed class FrameGate(TimeSpan settle, TimeSpan minInterval)
{
    private FrameSignal? _consumed, _candidate;
    private TimeSpan _firstChange, _lastChange, _lastStart;

    public FrameDecision Observe(FrameSignal frame, TimeSpan now)
    {
        if (_consumed is null) return Accept(frame, now);
        if (_candidate is null && !frame.IsDifferent(_consumed)) return FrameDecision.Ignore;
        if (_candidate is null || frame.IsDifferent(_candidate))
        {
            if (_candidate is null) _firstChange = now;
            _candidate = frame;
            _lastChange = now;
        }
        // An animated surface may never settle. Bound the delay even then.
        if ((now - _lastChange < settle && now - _firstChange < TimeSpan.FromSeconds(2))
            || now - _lastStart < minInterval) return FrameDecision.Changed;
        return Accept(frame, now);
    }

    private FrameDecision Accept(FrameSignal frame, TimeSpan now)
    {
        _candidate = null;
        _consumed = frame;
        _lastStart = now;
        return FrameDecision.Analyze;
    }
}
