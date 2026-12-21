using System;

// ReSharper disable once CheckNamespace
namespace Robust.Server.Console;

internal sealed class ConsoleRateLimiter
{
    public float RatePerSecond;
    public int Burst;

    private double _tokens;
    private TimeSpan _lastUpdate;
    private bool _initialized;

    public ConsoleRateLimiter(float ratePerSecond, int burst)
    {
        RatePerSecond = ratePerSecond;
        Burst = burst;
    }

    public bool TryTake(TimeSpan now)
    {
        if (RatePerSecond <= 0)
            return true;

        var burst = Math.Max(1, Burst);

        if (!_initialized)
        {
            _initialized = true;
            _tokens = burst;
            _lastUpdate = now;
        }
        else if (now > _lastUpdate)
        {
            _tokens = Math.Min(burst, _tokens + (now - _lastUpdate).TotalSeconds * RatePerSecond);
            _lastUpdate = now;
        }
        else
        {
            _tokens = Math.Min(burst, _tokens);
        }

        if (_tokens < 1)
            return false;

        _tokens -= 1;
        return true;
    }
}
