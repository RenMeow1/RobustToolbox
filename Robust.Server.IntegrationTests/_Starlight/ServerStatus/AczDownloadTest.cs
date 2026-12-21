using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Extensions.Primitives;
using Moq;
using NUnit.Framework;
using Robust.Server.ServerStatus;
using Robust.Shared;
using Robust.Shared.Configuration;

// ReSharper disable once CheckNamespace
namespace Robust.UnitTesting.Server.ServerStatus._Starlight;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public sealed class AczDownloadTest
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    private sealed class Response
    {
        public readonly List<(string Text, HttpStatusCode Code)> Texts = new();
        public MemoryStream? Stream;
    }

    private static StatusHost CreateHost()
    {
        var cfg = new Mock<IConfigurationManager>();
        cfg.Setup(c => c.GetCVar(CVars.BuildManifestUrl)).Returns("");
        cfg.Setup(c => c.GetCVar(CVars.AczStreamCompress)).Returns(false);
        cfg.Setup(c => c.GetCVar(CVars.AczStreamCompressLevel)).Returns(3);

        var host = new StatusHost();
        typeof(StatusHost).GetField("_cfg", Flags)!.SetValue(host, cfg.Object);

        var entries = new[]
        {
            new StatusHost.AczManifestEntry(3, 0, 0),
            new StatusHost.AczManifestEntry(2, 3, 0),
        };
        var info = new StatusHost.AczManifestInfo(
            Array.Empty<byte>(),
            false,
            "",
            new byte[] { 1, 2, 3, 4, 5 },
            entries,
            false);

        typeof(StatusHost).GetField("_aczPrepared", Flags)!.SetValue(host, info);
        typeof(StatusHost).GetField("_aczPrepareAttempted", Flags)!.SetValue(host, true);
        return host;
    }

    private static async Task<(bool Handled, Response Response)> Download(
        byte[] body,
        string? contentType = "application/octet-stream")
    {
        var host = CreateHost();
        var response = new Response();

        var headers = new Dictionary<string, StringValues>
        {
            ["X-Robust-Download-Protocol"] = "1",
        };
        if (contentType != null)
            headers["Content-Type"] = contentType;

        var context = new Mock<IStatusHandlerContext>();
        context.SetupGet(c => c.Url).Returns(new Uri("http://localhost/download"));
        context.SetupGet(c => c.RequestMethod).Returns(HttpMethod.Post);
        context.SetupGet(c => c.RequestHeaders).Returns(headers);
        context.SetupGet(c => c.ResponseHeaders).Returns(new Dictionary<string, string>());
        context.SetupGet(c => c.RequestBody).Returns(new MemoryStream(body));
        context.SetupProperty(c => c.KeepAlive);
        context.Setup(c => c.RespondAsync(It.IsAny<string>(), It.IsAny<HttpStatusCode>(), It.IsAny<string>()))
            .Callback((string text, HttpStatusCode code, string _) => response.Texts.Add((text, code)))
            .Returns(Task.CompletedTask);
        context.Setup(c => c.RespondStreamAsync(It.IsAny<HttpStatusCode>()))
            .Returns(() =>
            {
                Assert.That(response.Stream, Is.Null, "Response stream opened twice");
                response.Stream = new MemoryStream();
                return Task.FromResult<Stream>(response.Stream);
            });

        var method = typeof(StatusHost).GetMethod("HandleAczManifestDownload", Flags)!;
        var handled = await (Task<bool>) method.Invoke(host, new object[] { context.Object })!;
        return (handled, response);
    }

    [Test]
    public async Task ValidRequestStreamsFiles()
    {
        var (handled, response) = await Download(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 });

        Assert.That(handled);
        Assert.That(response.Texts, Is.Empty);
        // Stream header, then length + data for file 1 (2 bytes) and file 0 (3 bytes).
        Assert.That(response.Stream!.ToArray(), Has.Length.EqualTo(4 + 4 + 2 + 4 + 3));
    }

    [Test]
    public async Task UnalignedBodyIsRejected([Values(1, 5, 7)] int length)
    {
        var (handled, response) = await Download(new byte[length]);

        Assert.That(handled);
        Assert.That(response.Stream, Is.Null);
        Assert.That(response.Texts, Has.Count.EqualTo(1));
        Assert.That(response.Texts[0].Code, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task WrongContentTypeRespondsOnce()
    {
        var (handled, response) = await Download(new byte[4], "text/plain");

        Assert.That(handled);
        Assert.That(response.Stream, Is.Null);
        Assert.That(response.Texts, Has.Count.EqualTo(1));
        Assert.That(response.Texts[0].Code, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
