using System.Buffers.Binary;
using EarShare.Core;

namespace EarShare.ListenAlong;

/// <summary>
/// Accumulates 48 kHz stereo float samples into fixed 20 ms packets matching
/// the Listen Along wire format:
/// [4B sequence uint32 LE][8B captureTimeUs int64 LE][3840B 16-bit stereo PCM].
/// </summary>
public sealed class AudioFramePacketizer
{
    private readonly int _samplesPerFrame = AudioConfig.ListenAlongFrameSamplesPerChannel * AudioConfig.Channels;
    private readonly float[] _accumulator;
    private int _accumulatedCount;
    private long _frameStartCaptureTimeUs;
    private uint _sequence;

    public AudioFramePacketizer()
    {
        _accumulator = new float[_samplesPerFrame];
    }

    public void Reset()
    {
        _accumulatedCount = 0;
        _frameStartCaptureTimeUs = 0;
        _sequence = 0;
    }

    public void PushSamples(ReadOnlySpan<float> stereoFloatSamples, long captureTimeUs, Action<byte[]> onPacketReady)
    {
        int offset = 0;
        while (offset < stereoFloatSamples.Length)
        {
            if (_accumulatedCount == 0)
            {
                long elapsedSamples = offset / AudioConfig.Channels;
                long elapsedUs = elapsedSamples * 1_000_000L / AudioConfig.SampleRateHz;
                _frameStartCaptureTimeUs = captureTimeUs + elapsedUs;
            }

            int needed = _samplesPerFrame - _accumulatedCount;
            int available = stereoFloatSamples.Length - offset;
            int toCopy = Math.Min(needed, available);

            stereoFloatSamples.Slice(offset, toCopy).CopyTo(_accumulator.AsSpan(_accumulatedCount));
            _accumulatedCount += toCopy;
            offset += toCopy;

            if (_accumulatedCount == _samplesPerFrame)
            {
                byte[] packet = EncodePacket(_sequence++, _frameStartCaptureTimeUs, _accumulator);
                _accumulatedCount = 0;
                onPacketReady(packet);
            }
        }
    }

    public static byte[] EncodePacket(uint sequence, long captureTimeUs, ReadOnlySpan<float> stereoSamples)
    {
        int sampleCount = AudioConfig.ListenAlongFrameSamplesPerChannel * AudioConfig.Channels;
        if (stereoSamples.Length != sampleCount)
            throw new ArgumentException($"Expected {sampleCount} samples, got {stereoSamples.Length}.", nameof(stereoSamples));

        byte[] packet = new byte[AudioConfig.ListenAlongFrameBytes];
        Span<byte> span = packet.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0, 4), sequence);
        BinaryPrimitives.WriteInt64LittleEndian(span.Slice(4, 8), captureTimeUs);

        Span<byte> pcm = span.Slice(AudioConfig.ListenAlongHeaderBytes);
        for (int i = 0; i < sampleCount; i++)
        {
            float clamped = Math.Clamp(stereoSamples[i], -1.0f, 1.0f);
            short s16 = (short)Math.Round(clamped * short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.Slice(i * 2, 2), s16);
        }

        return packet;
    }
}
