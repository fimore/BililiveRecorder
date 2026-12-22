using System.Net;
using System.Net.Sockets;
using System.Reflection;
using BililiveRecorder.Core.Api.Http;
using BililiveRecorder.Core.Config.V3;
using Xunit;

namespace BililiveRecorder.WinUI.Tests;

// HttpClient.DefaultProxy is process-wide. Never let a different test inherit the fake proxy.
[CollectionDefinition("DefaultProxy", DisableParallelization = true)]
public class DefaultProxyCollection { }

[Collection("DefaultProxy")]
public class ApiProxyTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("127.0.0.1", true)]
    public async Task ApiFollowsSystemProxyOnStartupAndAfterTogglingAsync(string? bindAddress, bool initial)
    {
        using var destination = new TcpListener(IPAddress.Loopback, 0);
        using var proxy = new TcpListener(IPAddress.Loopback, 0);
        destination.Start();
        proxy.Start();
        var original = HttpClient.DefaultProxy;
        try
        {
            HttpClient.DefaultProxy = new TestProxy(new Uri($"http://{proxy.LocalEndpoint}"));
            var config = new GlobalConfig { NetworkTransportUseSystemProxy = initial, NetworkTransportBindAddress = bindAddress };
            using var api = new HttpApiClient(config);
            var field = typeof(HttpApiClient).GetField("client", BindingFlags.NonPublic | BindingFlags.Instance)!;
            foreach (var enabled in new[] { initial, !initial, initial })
            {
                config.NetworkTransportUseSystemProxy = enabled;
                // Exercise the actual API handler without sending a WBI request to the Internet.
                var client = Assert.IsType<HttpClient>(field.GetValue(api));
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var uri = $"http://{destination.LocalEndpoint}/probe";
                var request = client.GetStringAsync(uri, timeout.Token);
                var direct = destination.AcceptTcpClientAsync(timeout.Token).AsTask();
                var proxied = proxy.AcceptTcpClientAsync(timeout.Token).AsTask();
                var accepted = await Task.WhenAny(direct, proxied);
                using var peer = await accepted;
                using var stream = peer.GetStream();
                using var reader = new StreamReader(stream);
                var line = await reader.ReadLineAsync(timeout.Token);
                while (await reader.ReadLineAsync(timeout.Token) is { Length: > 0 }) { }
                await stream.WriteAsync("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: 2\r\n\r\nok"u8.ToArray(), timeout.Token);
                Assert.Equal("ok", await request);
                await timeout.CancelAsync();
                Assert.Same(enabled ? proxied : direct, accepted);
                Assert.Equal($"GET {(enabled ? uri : "/probe")} HTTP/1.1", line);
            }
        }
        finally
        {
            HttpClient.DefaultProxy = original;
        }
    }

    private sealed class TestProxy(Uri address) : IWebProxy
    {
        public ICredentials? Credentials { get; set; }
        public Uri GetProxy(Uri destination) => address;
        public bool IsBypassed(Uri host) => false;
    }
}
