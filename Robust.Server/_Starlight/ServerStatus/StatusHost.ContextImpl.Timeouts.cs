using System;
using System.IO;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Log;
using HttpListenerContext = SpaceWizards.HttpListener.HttpListenerContext;

// ReSharper disable once CheckNamespace
namespace Robust.Server.ServerStatus;

internal sealed partial class StatusHost
{
    private sealed partial class ContextImpl
    {
        private readonly ISawmill? _sawmill;
        private readonly TimeSpan _requestBodyTimeout;
        private readonly TimeSpan _writeStallTimeout;
        private Stream? _requestBody;
        private Stream? _responseBody;

        public ContextImpl(HttpListenerContext context, IConfigurationManager cfg, ISawmill sawmill) : this(context)
        {
            _sawmill = sawmill;
            _requestBodyTimeout = TimeSpan.FromSeconds(Math.Max(0, cfg.GetCVar(CVars.StatusRequestBodyTimeout)));
            _writeStallTimeout = TimeSpan.FromSeconds(Math.Max(0, cfg.GetCVar(CVars.StatusWriteStallTimeout)));
        }

        private Stream GetRequestBody()
        {
            if (_requestBody != null)
                return _requestBody;

            var inner = _context.Request.InputStream;
            _requestBody = _requestBodyTimeout > TimeSpan.Zero
                ? new StatusTimeoutStream(inner, OnTimeout, _requestBodyTimeout, _requestBodyTimeout)
                : inner;

            return _requestBody;
        }

        private Stream GetResponseStream()
        {
            if (_responseBody != null)
                return _responseBody;

            var inner = _context.Response.OutputStream;
            _responseBody = _writeStallTimeout > TimeSpan.Zero
                ? new StatusTimeoutStream(inner, OnTimeout, _writeStallTimeout, null)
                : inner;

            return _responseBody;
        }

        private void CloseResponse()
        {
            if (GetResponseStream() is StatusTimeoutStream guarded)
                guarded.RunGuarded(_context.Response.Close);
            else
                _context.Response.Close();
        }

        private void OnTimeout()
        {
            _sawmill?.Debug($"Aborting HTTP request from {_context.Request.RemoteEndPoint}: timed out");

            try
            {
                _context.Response.Abort();
            }
            catch (Exception e)
            {
                _sawmill?.Debug($"Failed to abort timed out HTTP request: {e.Message}");
            }
        }
    }
}
