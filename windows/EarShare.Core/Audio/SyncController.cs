namespace EarShare.Core.Audio;

/// <summary>
/// Watches smoothed ring buffer fill against target fill and computes a tiny
/// resampling ratio adjustment (within +/- 0.5%) to compensate for clock drift
/// between the Main output and each extra output.
/// </summary>
public sealed class SyncController
{
    private double _smoothedFillMs;
    private bool _hasSample;
    private double _currentRatio = 1.0;

    public double CurrentResampleRatio => _currentRatio;
    public double SmoothedFillMs => _smoothedFillMs;

    public void Reset(double initialFillMs = 0)
    {
        _smoothedFillMs = initialFillMs;
        _hasSample = initialFillMs > 0;
        _currentRatio = 1.0;
    }

    /// <summary>
    /// Updates the drift compensation ratio.
    /// Positive fill error (actual > target) yields ratio > 1.0 so the sink consumes slightly faster.
    /// Negative fill error (actual < target) yields ratio < 1.0 so the sink consumes slightly slower.
    /// </summary>
    public double Update(double actualFillMs, double targetFillMs)
    {
        if (!_hasSample)
        {
            _smoothedFillMs = actualFillMs;
            _hasSample = true;
        }
        else
        {
            _smoothedFillMs += AudioConfig.FillSmoothingAlpha * (actualFillMs - _smoothedFillMs);
        }

        double errorMs = _smoothedFillMs - targetFillMs;
        if (Math.Abs(errorMs) <= AudioConfig.DriftErrorDeadbandMs)
        {
            // Gently relax toward unity when within the deadband.
            _currentRatio += (1.0 - _currentRatio) * 0.25;
            return _currentRatio;
        }

        double delta = Math.Clamp(
            errorMs * AudioConfig.DriftProportionalGain,
            -AudioConfig.DriftMaxRatioDelta,
            AudioConfig.DriftMaxRatioDelta);

        _currentRatio = 1.0 + delta;
        return _currentRatio;
    }
}
