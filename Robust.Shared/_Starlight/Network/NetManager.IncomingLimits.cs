using System;
using System.Collections.Generic;
using Robust.Shared.Network.Messages.Transfer;
using Robust.Shared.Upload;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network;

public sealed partial class NetManager : IClientEventFilterHost
{
    private static readonly HashSet<Type> IncomingLimitExempt =
    [
        typeof(MsgTransferData),
        typeof(GamePrototypeLoadMessage),
    ];

    Func<INetChannel, Type, bool>? IClientEventFilterHost.ClientEventFilter { get; set; }

    private int _maxClientMessageSize;
    private int _clientMessageRate;
    private int _clientMessageBurst;

    private void InitializeIncomingLimits()
    {
        if (!IsServer)
            return;

        _config.OnValueChanged(CVars.NetMaxClientMessageSize, v => _maxClientMessageSize = v, true);
        _config.OnValueChanged(CVars.NetClientMessageRate, v => _clientMessageRate = v, true);
        _config.OnValueChanged(CVars.NetClientMessageBurst, v => _clientMessageBurst = v, true);
    }

    private bool CheckIncomingLimits(NetChannel channel, Type type, int bytes)
    {
        if (!IsServer || IncomingLimitExempt.Contains(type))
            return true;

        if (channel.IncomingLimitExceeded)
            return false;

        string reason;
        if (_maxClientMessageSize > 0 && bytes > _maxClientMessageSize)
            reason = "message is too large";
        else if (!channel.IncomingBudget.TryTake(_timing.RealTime, bytes, _clientMessageRate, _clientMessageBurst))
            reason = "too much data";
        else
            return true;

        channel.IncomingLimitExceeded = true;
        _logger.Warning(
            $"{channel.RemoteEndPoint}: Disconnecting {channel.UserName} ({channel.UserId}), {reason}: {type.Name}, {bytes} bytes");
        channel.Disconnect("Sent too much data to the server.");
        return false;
    }

    internal struct ByteBudget
    {
        private double _used;
        private TimeSpan _lastUpdate;

        public bool TryTake(TimeSpan now, int bytes, int rate, int burst)
        {
            if (rate <= 0)
                return true;

            if (now > _lastUpdate)
            {
                _used = Math.Max(0, _used - (now - _lastUpdate).TotalSeconds * rate);
                _lastUpdate = now;
            }

            if (_used + bytes > burst)
                return false;

            _used += bytes;
            return true;
        }
    }
}
