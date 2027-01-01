using System.Diagnostics;

namespace Zipify.Core.Progress;

/// <summary>
/// Turns a running byte/entry count into the speed and ETA fields of <see cref="ArchiveProgress"/>.
/// Smooths throughput with an exponential moving average so the UI figure does not jitter.
/// Not thread-safe; a single operation owns one meter.
/// </summary>
public sealed class ThroughputMeter
{
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private long _lastBytes;
    private TimeSpan _lastElapsed = TimeSpan.Zero;
    private double _smoothedBytesPerSecond;

    public TimeSpan Elapsed => _stopwatch.Elapsed;

    /// <summary>Records cumulative progress and returns the current smoothed throughput (bytes/sec).</summary>
    public double Update(long cumulativeBytes)
    {
        var now = _stopwatch.Elapsed;
        var dt = (now - _lastElapsed).TotalSeconds;
        if (dt >= 0.1)
        {
            var instant = (cumulativeBytes - _lastBytes) / dt;
            _smoothedBytesPerSecond = _smoothedBytesPerSecond == 0
                ? instant
                : (0.3 * instant) + (0.7 * _smoothedBytesPerSecond);
            _lastBytes = cumulativeBytes;
            _lastElapsed = now;
        }
        return _smoothedBytesPerSecond;
    }

    /// <summary>Estimated time to process <paramref name="remainingBytes"/> at the current rate.</summary>
    public TimeSpan? EstimateRemaining(long? remainingBytes)
    {
        if (remainingBytes is null || _smoothedBytesPerSecond <= 0) return null;
        return TimeSpan.FromSeconds(remainingBytes.Value / _smoothedBytesPerSecond);
    }
}
