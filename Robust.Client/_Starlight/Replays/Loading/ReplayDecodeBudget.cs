using System;
using System.Threading;

// ReSharper disable once CheckNamespace
namespace Robust.Client.Replays.Loading;

/// <summary>
/// Limits the memory used by replay blocks that are decoded in parallel.
/// </summary>
internal sealed class ReplayDecodeBudget
{
    private readonly long _budget;
    private readonly object _lock = new();
    private long _reserved;
    private int _turn;
    private bool _cancelled;

    public ReplayDecodeBudget(long budget)
    {
        _budget = Math.Max(0, budget);
    }

    public long Reserved
    {
        get
        {
            lock (_lock)
            {
                return _reserved;
            }
        }
    }

    public void WaitTurn(int index)
    {
        lock (_lock)
        {
            while (_turn != index)
            {
                ThrowIfCancelled();
                Monitor.Wait(_lock);
            }

            ThrowIfCancelled();
        }
    }

    public void Reserve(long cost)
    {
        lock (_lock)
        {
            try
            {
                while (_reserved > 0 && _reserved + cost > _budget)
                {
                    ThrowIfCancelled();
                    Monitor.Wait(_lock);
                }

                ThrowIfCancelled();
                _reserved += cost;
            }
            finally
            {
                _turn++;
                Monitor.PulseAll(_lock);
            }
        }
    }

    public void EndTurn()
    {
        lock (_lock)
        {
            _turn++;
            Monitor.PulseAll(_lock);
        }
    }

    public void Release(long cost)
    {
        lock (_lock)
        {
            _reserved = Math.Max(0, _reserved - cost);
            Monitor.PulseAll(_lock);
        }
    }

    public void Cancel()
    {
        lock (_lock)
        {
            _cancelled = true;
            Monitor.PulseAll(_lock);
        }
    }

    private void ThrowIfCancelled()
    {
        if (_cancelled)
            throw new OperationCanceledException("Replay loading was aborted.");
    }
}
