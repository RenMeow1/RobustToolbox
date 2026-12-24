using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Serialization.Markdown;
using YamlDotNet.RepresentationModel;
using Timer = Robust.Shared.Timing.Timer;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.ViewVariables;

internal abstract partial class ViewVariablesManager
{
    internal int PendingPathRequestCount =>
        _readRequests.Count + _writeRequests.Count + _invokeRequests.Count + _listRequests.Count;

    private Task<T> SendPathRequest<T>(
        Dictionary<uint, PendingPathRequest<T>> requests,
        MsgViewVariablesPathReq msg,
        ICommonSession? session)
    {
        var channel = _netMan.IsServer
            ? session?.Channel
            : (_netMan as IClientNetManager)?.ServerChannel;

        var request = new PendingPathRequest<T>(channel);

        if (channel is not { IsConnected: true })
        {
            request.Fail("The target of the ViewVariables request is not connected.");
            return request.Task;
        }

        requests.Add(msg.RequestId, request);

        try
        {
            SendMessage(msg, channel);
        }
        catch
        {
            requests.Remove(msg.RequestId);
            throw;
        }

        var timeout = _config.GetCVar(CVars.ViewVariablesPathRequestTimeout);
        if (timeout > 0)
        {
            Timer.Spawn(TimeSpan.FromSeconds(timeout),
                () =>
                {
                    if (requests.Remove(msg.RequestId))
                        request.Fail("The ViewVariables request timed out.");
                },
                request.TimeoutCancel.Token);
        }

        return request.Task;
    }

    private static bool TryTakePathRequest<T>(
        Dictionary<uint, PendingPathRequest<T>> requests,
        MsgViewVariablesPathRes res,
        [NotNullWhen(true)] out PendingPathRequest<T>? request)
    {
        if (!requests.TryGetValue(res.RequestId, out request) || !ReferenceEquals(request.Channel, res.MsgChannel))
            return false;

        requests.Remove(res.RequestId);
        return true;
    }

    private void OnPathRequestTargetDisconnected(object? sender, NetDisconnectedArgs args)
    {
        FailPathRequests(_readRequests, args.Channel);
        FailPathRequests(_writeRequests, args.Channel);
        FailPathRequests(_invokeRequests, args.Channel);
        FailPathRequests(_listRequests, args.Channel);
    }

    private static void FailPathRequests<T>(Dictionary<uint, PendingPathRequest<T>> requests, INetChannel channel)
    {
        foreach (var (id, request) in requests.Where(r => ReferenceEquals(r.Value.Channel, channel)).ToArray())
        {
            if (requests.Remove(id))
                request.Fail("The target of the ViewVariables request disconnected.");
        }
    }

    private async void HandlePathRequest<TReq>(
        TReq req,
        Func<TReq, Task> handler,
        Func<TReq, MsgViewVariablesPathRes> createResponse)
        where TReq : MsgViewVariablesPathReq
    {
        try
        {
            await handler(req);
        }
        catch (Exception e)
        {
            Sawmill.Debug($"{typeof(TReq).Name} from {req.MsgChannel} failed: {e.GetType().Name}");

            try
            {
                var res = createResponse(req);
                res.ResponseCode = ViewVariablesResponseCode.InvalidRequest;
                SendMessage(res, req.MsgChannel);
            }
            catch (Exception sendException)
            {
                Sawmill.Debug($"Could not send {typeof(TReq).Name} error response: {sendException.GetType().Name}");
            }
        }
    }

    private object? DeserializeValueStrict(Type type, string value)
    {
        if (ResolvePath(value)?.Get() is { } resolved && resolved.GetType().IsAssignableTo(type))
            return resolved;

        if (value.Length == 0 || type == typeof(void))
            return null;

        return ReadSerializedValue(type, value);
    }

    private object? ReadSerializedValue(Type type, string value)
    {
        using TextReader stream = new StringReader(value);
        var yamlStream = new YamlStream();
        yamlStream.Load(stream);
        var document = yamlStream.Documents[0];
        var rootNode = document.RootNode;
        return _serMan.Read(type, rootNode.ToDataNode());
    }

    private sealed class PendingPathRequest<T>(INetChannel? channel)
    {
        private readonly TaskCompletionSource<T> _tcs = new();

        public readonly INetChannel? Channel = channel;
        public readonly CancellationTokenSource TimeoutCancel = new();

        public Task<T> Task => _tcs.Task;

        public void TrySetResult(T result)
        {
            TimeoutCancel.Cancel();
            _tcs.TrySetResult(result);
        }

        public void Fail(string reason)
        {
            TimeoutCancel.Cancel();
            _tcs.TrySetException(new ViewVariablesRemoteException(reason));

            _ = _tcs.Task.Exception;
        }
    }
}
