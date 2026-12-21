using System;
using System.Threading;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network;

public sealed partial class NetManager
{
    private const string HandshakeTimeoutReason = "Handshake timed out.";

    private async Task<bool> AwaitSetupHandshake(INetChannel channel, Task handshake)
    {
        using var deadline = new HandshakeDeadline(_config.GetCVar(CVars.NetHandshakeSetupTimeout));

        if (await Task.WhenAny(handshake, deadline.TimeoutTask) != handshake)
        {
            _logger.Info("{ConnectionEndpoint}: Setup handshake timed out, disconnecting", channel.RemoteEndPoint);
            channel.Disconnect(HandshakeTimeoutReason);
            return false;
        }

        await handshake;
        return true;
    }

    internal sealed class HandshakeDeadline : IDisposable
    {
        private readonly CancellationTokenSource _timeout = new();
        private readonly CancellationTokenSource _stop = new();
        private readonly TaskCompletionSource _timeoutTcs = new();

        public CancellationToken Token => _timeout.Token;
        public Task TimeoutTask => _timeoutTcs.Task;
        public bool TimedOut => _timeout.IsCancellationRequested;

        /// <param name="seconds">Timeout in seconds, 0 or less disables it.</param>
        public HandshakeDeadline(float seconds)
        {
            if (seconds > 0)
                Run(TimeSpan.FromSeconds(seconds));
        }

        private async void Run(TimeSpan delay)
        {
            try
            {
                await Task.Delay(delay, _stop.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (_stop.IsCancellationRequested)
                return;

            _timeout.Cancel();
            _timeoutTcs.TrySetResult();
        }

        public void Dispose()
        {
            _stop.Cancel();
        }
    }
}
