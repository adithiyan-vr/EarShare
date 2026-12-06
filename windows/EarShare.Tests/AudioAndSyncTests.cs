using EarShare.Core;
using EarShare.Core.Audio;
using Xunit;

namespace EarShare.Tests;

public sealed class AudioRingBufferTests
{
    [Fact]
    public void WriteAndRead_WrapsCleanlyAcrossCapacity()
    {
        var rb = new AudioRingBuffer(capacityFrames: 8, channels: 2);

        float[] first = [1, -1, 2, -2, 3, -3, 4, -4, 5, -5]; // 5 frames
        rb.Write(first);
        Assert.Equal(5, rb.BufferedFrames);

        float[] out1 = new float[6]; // 3 frames
        int read1 = rb.Read(out1, 3);
        Assert.Equal(3, read1);
        Assert.Equal([1, -1, 2, -2, 3, -3], out1);

        float[] second = [6, -6, 7, -7, 8, -8, 9, -9, 10, -10]; // 5 frames (wraps around 8)
        rb.Write(second);
        Assert.Equal(7, rb.BufferedFrames);

        float[] out2 = new float[14];
        int read2 = rb.Read(out2, 7);
        Assert.Equal(7, read2);
        Assert.Equal([4, -4, 5, -5, 6, -6, 7, -7, 8, -8, 9, -9, 10, -10], out2);
        Assert.Equal(0, rb.OverflowCount);
        Assert.Equal(0, rb.UnderrunCount);
    }

    [Fact]
    public void Overflow_DropsOldestFramesAndCountsOverflow()
    {
        var rb = new AudioRingBuffer(capacityFrames: 4, channels: 2);
        rb.Write([1, 1, 2, 2, 3, 3]); // 3 frames
        rb.Write([4, 4, 5, 5, 6, 6]); // +3 frames -> drops oldest 2 frames

        Assert.Equal(4, rb.BufferedFrames);
        Assert.Equal(1, rb.OverflowCount);

        float[] readBuf = new float[8];
        int read = rb.Read(readBuf, 4);
        Assert.Equal(4, read);
        Assert.Equal([3, 3, 4, 4, 5, 5, 6, 6], readBuf);
    }

    [Fact]
    public void Underrun_IncrementsCounter()
    {
        var rb = new AudioRingBuffer(capacityFrames: 8, channels: 2);
        rb.Write([0.5f, -0.5f]);

        float[] readBuf = new float[8];
        int read = rb.Read(readBuf, 4);
        Assert.Equal(1, read);
        Assert.Equal(1, rb.UnderrunCount);
    }
}

public sealed class OutputPipelineAndSyncTests
{
    [Fact]
    public void SyncController_BoundsRatioAndCompensatesFastAndSlowClocks()
    {
        var sync = new SyncController();
        sync.Reset(200);

        double highRatio = sync.Update(actualFillMs: 240, targetFillMs: 200);
        Assert.InRange(highRatio, 1.0001, 1.0 + AudioConfig.DriftMaxRatioDelta);

        sync.Reset(200);
        double lowRatio = sync.Update(actualFillMs: 160, targetFillMs: 200);
        Assert.InRange(lowRatio, 1.0 - AudioConfig.DriftMaxRatioDelta, 0.9999);
    }

    [Fact]
    public void OutputPipeline_SimulatedClockDrift_StaysWithin10Ms()
    {
        var pipeline = new OutputPipeline(new Core.Models.OutputPipelineConfig(
            "dev-1", "Wired", Core.Models.AudioDeviceType.Wired, DelayMs: 140));

        // 10 ms chunks at 48 kHz = 480 frames (960 floats)
        float[] inputChunk = new float[480 * 2];
        Array.Fill(inputChunk, 0.5f);

        // Simulate a sink running slightly fast (+0.1% -> pulls 481 frames occasionally)
        float[] renderChunk = new float[480 * 2];
        for (int tick = 0; tick < 500; tick++) // 5 seconds simulated
        {
            pipeline.PushCapturedSamples(inputChunk);
            pipeline.PullRenderSamples(renderChunk, renderChunk.Length);
            if (tick % 2 == 0)
            {
                float[] extra = new float[2]; // +1 extra frame every 20 ms (~0.1% faster clock)
                pipeline.PullRenderSamples(extra, extra.Length);
            }
            if (tick % 20 == 0)
            {
                pipeline.UpdateSync();
            }
        }

        double fillErrorMs = Math.Abs(pipeline.BufferFillMs - pipeline.TargetFillMs);
        Assert.True(fillErrorMs < 10.0, $"Expected drift error < 10 ms, got {fillErrorMs:F2} ms");
    }

    [Fact]
    public void OutputPipeline_UnderrunZeroesOutputInsteadOfLoopingOldAudio()
    {
        var pipeline = new OutputPipeline(new Core.Models.OutputPipelineConfig(
            "dev-1", "Wired", Core.Models.AudioDeviceType.Wired, Volume: 1.0f, DelayMs: 0));

        float[] outBuf = new float[960]; // 480 frames
        Array.Fill(outBuf, 0.99f);

        // Pull with empty buffer -> must silence all samples
        pipeline.PullRenderSamples(outBuf, outBuf.Length);
        Assert.All(outBuf, s => Assert.Equal(0f, s));
        Assert.True(pipeline.UnderrunCount > 0);
    }

    [Fact]
    public void TestClickGenerator_StopsAutomaticallyAfter30Seconds()
    {
        var gen = new TestClickGenerator();
        float[] buf = new float[AudioConfig.SampleRateHz * AudioConfig.Channels]; // 1 sec per call
        for (int sec = 0; sec < AudioConfig.TestClickDurationSec; sec++)
        {
            gen.FillStereoFloatSamples(buf, buf.Length);
        }
        Assert.False(gen.IsCompleted);

        gen.FillStereoFloatSamples(buf, buf.Length);
        Assert.True(gen.IsCompleted);
    }
}
