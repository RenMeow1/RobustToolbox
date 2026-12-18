using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Robust.Shared;
using HttpListenerContext = SpaceWizards.HttpListener.HttpListenerContext;

// ReSharper disable once CheckNamespace
namespace Robust.Server.ServerStatus;

internal sealed partial class StatusHost
{
    private SemaphoreSlim _downloadSemaphore = default!;
    private int _downloadMaxPending;
    private int _downloadPending;
    private readonly Dictionary<IPAddress, int> _downloadsPerIp = new();

    private void InitDownloadLimits()
    {
        var maxDownloads = Math.Max(1, _cfg.GetCVar(CVars.StatusMaxDownloadConnections));
        _downloadSemaphore = new SemaphoreSlim(maxDownloads, maxDownloads);
        _downloadMaxPending = maxDownloads + Math.Max(0, _cfg.GetCVar(CVars.StatusDownloadQueueSize));
    }

    private static bool IsAczDownloadRequest(HttpListenerContext context)
    {
        return context.Request.HttpMethod == "POST" && context.Request.Url?.AbsolutePath == "/download";
    }

    private bool TryDispatchDownload(Task<HttpListenerContext> getContextTask)
    {
        if (!getContextTask.IsCompletedSuccessfully)
            return false;

#pragma warning disable RA0004
        var context = getContextTask.Result;
#pragma warning restore RA0004
        if (!IsAczDownloadRequest(context))
            return false;

        Task.Run(() => ProcessDownloadRequestAsync(context));
        return true;
    }

    private async Task ProcessDownloadRequestAsync(HttpListenerContext context)
    {
        IPAddress? trackedAddress = null;

        try
        {
            if (Interlocked.Increment(ref _downloadPending) > _downloadMaxPending)
            {
                RejectDownload(context, HttpStatusCode.ServiceUnavailable, "download queue is full");
                return;
            }

            var address = context.Request.RemoteEndPoint?.Address;
            var maxPerIp = _cfg.GetCVar(CVars.StatusMaxDownloadConnectionsPerIp);
            if (address != null && maxPerIp > 0)
            {
                if (!TryAddIpDownload(address, maxPerIp))
                {
                    RejectDownload(context, HttpStatusCode.TooManyRequests, "too many downloads from this address");
                    return;
                }

                trackedAddress = address;
            }

            var queueTimeout = TimeSpan.FromSeconds(Math.Max(0, _cfg.GetCVar(CVars.StatusDownloadQueueTimeout)));
            if (!await _downloadSemaphore.WaitAsync(queueTimeout))
            {
                RejectDownload(context, HttpStatusCode.ServiceUnavailable, "timed out waiting for a download slot");
                return;
            }

            try
            {
                await ProcessRequestAsync(context);
            }
            finally
            {
                _downloadSemaphore.Release();
            }
        }
        catch (Exception e)
        {
            _httpSawmill.Error($"Error inside ProcessDownloadRequestAsync:\n{e}");
        }
        finally
        {
            if (trackedAddress != null)
                RemoveIpDownload(trackedAddress);

            Interlocked.Decrement(ref _downloadPending);
        }
    }

    private bool TryAddIpDownload(IPAddress address, int maxPerIp)
    {
        lock (_downloadsPerIp)
        {
            _downloadsPerIp.TryGetValue(address, out var count);
            if (count >= maxPerIp)
                return false;

            _downloadsPerIp[address] = count + 1;
            return true;
        }
    }

    private void RemoveIpDownload(IPAddress address)
    {
        lock (_downloadsPerIp)
        {
            if (!_downloadsPerIp.TryGetValue(address, out var count))
                return;

            if (count <= 1)
                _downloadsPerIp.Remove(address);
            else
                _downloadsPerIp[address] = count - 1;
        }
    }

    private void RejectDownload(HttpListenerContext context, HttpStatusCode code, string reason)
    {
        _httpSawmill.Debug($"Rejected download from {context.Request.RemoteEndPoint}: {reason}");

        try
        {
            context.Response.KeepAlive = false;
            context.Response.StatusCode = (int)code;
            context.Response.AddHeader("Retry-After", "10");
            context.Response.Close();
        }
        catch (Exception e)
        {
            _httpSawmill.Debug($"Failed to send download rejection: {e.Message}");
        }
    }
}
