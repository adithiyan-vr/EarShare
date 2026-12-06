namespace EarShare.Core.Audio;

/// <summary>
/// Fixed-capacity, frame-aligned ring buffer for interleaved stereo float audio.
/// Designed for single-producer (capture/bus) and single-consumer (render) threads
/// with zero heap allocations during read/write.
/// </summary>
public sealed class AudioRingBuffer
{
    private readonly float[] _buffer;
    private readonly int _capacityFrames;
    private readonly int _channels;

    // Monotonically increasing frame counters; wrapped with modulo on index access.
    private long _writeFrameCount;
    private long _readFrameCount;
    private long _overflowCount;
    private long _underrunCount;

    public AudioRingBuffer(int capacityFrames, int channels = AudioConfig.Channels)
    {
        if (capacityFrames <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacityFrames), "Capacity must be positive.");
        if (channels <= 0)
            throw new ArgumentOutOfRangeException(nameof(channels), "Channel count must be positive.");

        _capacityFrames = capacityFrames;
        _channels = channels;
        _buffer = new float[capacityFrames * channels];
    }

    public int CapacityFrames => _capacityFrames;
    public int Channels => _channels;

    public int BufferedFrames
    {
        get
        {
            long written = Volatile.Read(ref _writeFrameCount);
            long read = Volatile.Read(ref _readFrameCount);
            long diff = written - read;
            if (diff < 0) return 0;
            if (diff > _capacityFrames) return _capacityFrames;
            return (int)diff;
        }
    }

    public double BufferedMs => AudioConfig.FramesToMs(BufferedFrames);
    public long OverflowCount => Interlocked.Read(ref _overflowCount);
    public long UnderrunCount => Interlocked.Read(ref _underrunCount);

    public void Clear()
    {
        long written = Volatile.Read(ref _writeFrameCount);
        Volatile.Write(ref _readFrameCount, written);
    }

    /// <summary>
    /// Writes interleaved frames. If incoming data exceeds remaining capacity,
    /// oldest frames are dropped by advancing the read position and counting an overflow.
    /// </summary>
    public void Write(ReadOnlySpan<float> interleavedSamples)
    {
        int incomingFrames = interleavedSamples.Length / _channels;
        if (incomingFrames <= 0) return;

        // If a single write is larger than the entire buffer, keep only the newest tail.
        if (incomingFrames >= _capacityFrames)
        {
            int skipFrames = incomingFrames - _capacityFrames;
            interleavedSamples = interleavedSamples.Slice(skipFrames * _channels, _capacityFrames * _channels);
            incomingFrames = _capacityFrames;
            Interlocked.Increment(ref _overflowCount);
            long currentWrite = Volatile.Read(ref _writeFrameCount);
            Volatile.Write(ref _readFrameCount, currentWrite);
        }

        long writePos = Volatile.Read(ref _writeFrameCount);
        long readPos = Volatile.Read(ref _readFrameCount);
        long used = writePos - readPos;
        long free = _capacityFrames - used;

        if (incomingFrames > free)
        {
            long dropFrames = incomingFrames - free;
            Volatile.Write(ref _readFrameCount, readPos + dropFrames);
            Interlocked.Increment(ref _overflowCount);
        }

        int startIdx = (int)(writePos % _capacityFrames);
        int firstChunkFrames = Math.Min(incomingFrames, _capacityFrames - startIdx);
        int firstChunkSamples = firstChunkFrames * _channels;

        interleavedSamples.Slice(0, firstChunkSamples)
            .CopyTo(_buffer.AsSpan(startIdx * _channels, firstChunkSamples));

        int remainingFrames = incomingFrames - firstChunkFrames;
        if (remainingFrames > 0)
        {
            int remainingSamples = remainingFrames * _channels;
            interleavedSamples.Slice(firstChunkSamples, remainingSamples)
                .CopyTo(_buffer.AsSpan(0, remainingSamples));
        }

        Volatile.Write(ref _writeFrameCount, writePos + incomingFrames);
    }

    /// <summary>
    /// Writes zero-valued silence frames directly into the ring buffer without allocating.
    /// </summary>
    public void WriteSilence(int frameCount)
    {
        if (frameCount <= 0) return;
        int framesToWrite = Math.Min(frameCount, _capacityFrames);

        long writePos = Volatile.Read(ref _writeFrameCount);
        long readPos = Volatile.Read(ref _readFrameCount);
        long free = _capacityFrames - (writePos - readPos);
        if (framesToWrite > free)
        {
            Volatile.Write(ref _readFrameCount, readPos + (framesToWrite - free));
            Interlocked.Increment(ref _overflowCount);
        }

        int startIdx = (int)(writePos % _capacityFrames);
        int firstChunkFrames = Math.Min(framesToWrite, _capacityFrames - startIdx);
        _buffer.AsSpan(startIdx * _channels, firstChunkFrames * _channels).Clear();

        int remainingFrames = framesToWrite - firstChunkFrames;
        if (remainingFrames > 0)
        {
            _buffer.AsSpan(0, remainingFrames * _channels).Clear();
        }

        Volatile.Write(ref _writeFrameCount, writePos + framesToWrite);
    }

    /// <summary>
    /// Reads up to requested frames into destination. Returns actual frames read.
    /// </summary>
    public int Read(Span<float> destination, int requestedFrames)
    {
        if (requestedFrames <= 0) return 0;
        int maxFramesInDest = destination.Length / _channels;
        int framesWanted = Math.Min(requestedFrames, maxFramesInDest);

        long writePos = Volatile.Read(ref _writeFrameCount);
        long readPos = Volatile.Read(ref _readFrameCount);
        long available = Math.Max(0L, writePos - readPos);
        int toRead = (int)Math.Min(framesWanted, available);

        if (toRead > 0)
        {
            int startIdx = (int)(readPos % _capacityFrames);
            int firstChunkFrames = Math.Min(toRead, _capacityFrames - startIdx);
            int firstChunkSamples = firstChunkFrames * _channels;

            _buffer.AsSpan(startIdx * _channels, firstChunkSamples)
                .CopyTo(destination.Slice(0, firstChunkSamples));

            int remainingFrames = toRead - firstChunkFrames;
            if (remainingFrames > 0)
            {
                int remainingSamples = remainingFrames * _channels;
                _buffer.AsSpan(0, remainingSamples)
                    .CopyTo(destination.Slice(firstChunkSamples, remainingSamples));
            }

            Volatile.Write(ref _readFrameCount, readPos + toRead);
        }

        if (toRead < framesWanted)
        {
            Interlocked.Increment(ref _underrunCount);
        }

        return toRead;
    }

    /// <summary>
    /// Peeks a frame at offset from current read head without advancing the read pointer.
    /// Returns false if fewer than (frameOffset + 1) frames are available.
    /// </summary>
    public bool TryPeekFrame(int frameOffset, out float left, out float right)
    {
        long writePos = Volatile.Read(ref _writeFrameCount);
        long readPos = Volatile.Read(ref _readFrameCount);
        if (frameOffset < 0 || writePos - readPos <= frameOffset)
        {
            left = 0f;
            right = 0f;
            return false;
        }

        int idx = (int)((readPos + frameOffset) % _capacityFrames) * _channels;
        left = _buffer[idx];
        right = _channels > 1 ? _buffer[idx + 1] : left;
        return true;
    }

    public void AdvanceRead(int frames)
    {
        if (frames <= 0) return;
        long writePos = Volatile.Read(ref _writeFrameCount);
        long readPos = Volatile.Read(ref _readFrameCount);
        long advance = Math.Min(frames, Math.Max(0L, writePos - readPos));
        Volatile.Write(ref _readFrameCount, readPos + advance);
    }

    public void RecordUnderrun() => Interlocked.Increment(ref _underrunCount);
}
