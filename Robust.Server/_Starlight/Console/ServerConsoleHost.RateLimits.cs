using System;
using System.Collections.Generic;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.IoC;
using Robust.Shared.Network;
using Robust.Shared.Timing;

// ReSharper disable once CheckNamespace
namespace Robust.Server.Console;

internal partial class ServerConsoleHost
{
    private static readonly TimeSpan RateLimitLogInterval = TimeSpan.FromSeconds(10);

    [Dependency] private IConfigurationManager _rateLimitCfg = default!;
    [Dependency] private IGameTiming _rateLimitTiming = default!;

    private readonly Dictionary<INetChannel, ChannelConsoleLimits> _channelConsoleLimits = new();

    private float _cmdRate;
    private int _cmdBurst;
    private float _completionRate;
    private int _completionBurst;
    private float _regRate;
    private int _regBurst;

    private enum ConsoleLimitKind : byte
    {
        Command,
        Completion,
        Registration,
    }

    private sealed class ChannelConsoleLimits
    {
        public readonly ConsoleRateLimiter Command = new(0, 0);
        public readonly ConsoleRateLimiter Completion = new(0, 0);
        public readonly ConsoleRateLimiter Registration = new(0, 0);
        public int Dropped;
        public TimeSpan NextLog;
    }

    private void InitializeRateLimits()
    {
        _rateLimitCfg.OnValueChanged(CVars.ConsoleCommandRate, v => _cmdRate = v, true);
        _rateLimitCfg.OnValueChanged(CVars.ConsoleCommandBurst, v => _cmdBurst = v, true);
        _rateLimitCfg.OnValueChanged(CVars.ConsoleCompletionRate, v => _completionRate = v, true);
        _rateLimitCfg.OnValueChanged(CVars.ConsoleCompletionBurst, v => _completionBurst = v, true);
        _rateLimitCfg.OnValueChanged(CVars.ConsoleRegistrationRatePerMinute, v => _regRate = v / 60f, true);
        _rateLimitCfg.OnValueChanged(CVars.ConsoleRegistrationBurst, v => _regBurst = v, true);

        NetManager.Disconnect += (_, args) => _channelConsoleLimits.Remove(args.Channel);
    }

    private bool CheckConsoleRateLimit(INetChannel channel, ConsoleLimitKind kind)
    {
        if (!channel.IsConnected)
            return false;

        if (!_channelConsoleLimits.TryGetValue(channel, out var limits))
        {
            limits = new ChannelConsoleLimits();
            _channelConsoleLimits.Add(channel, limits);
        }

        var limiter = kind switch
        {
            ConsoleLimitKind.Command => limits.Command,
            ConsoleLimitKind.Completion => limits.Completion,
            _ => limits.Registration,
        };

        (limiter.RatePerSecond, limiter.Burst) = kind switch
        {
            ConsoleLimitKind.Command => (_cmdRate, _cmdBurst),
            ConsoleLimitKind.Completion => (_completionRate, _completionBurst),
            _ => (_regRate, _regBurst),
        };

        var now = _rateLimitTiming.RealTime;
        if (limiter.TryTake(now))
            return true;

        limits.Dropped += 1;
        if (now >= limits.NextLog)
        {
            Sawmill.Warning($"Console {kind} rate limit hit by {channel.UserName}, dropped {limits.Dropped} message(s)");
            limits.Dropped = 0;
            limits.NextLog = now + RateLimitLogInterval;
        }

        return false;
    }
}
