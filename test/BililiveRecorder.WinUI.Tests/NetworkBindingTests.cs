using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using BililiveRecorder.Core.Api;
using BililiveRecorder.Core.Api.Danmaku;
using BililiveRecorder.Core.Api.Http;
using BililiveRecorder.Core.Config;
using BililiveRecorder.Core.Config.V3;
using BililiveRecorder.WinUI.Services;
using Serilog;
using Xunit;

namespace BililiveRecorder.WinUI.Tests;

public class NetworkBindingTests : TestDirectory
{
    private const string MissingAdapter = "missing-nic-394b78ba-63fe-4273-9971-350277026568";
    private const string Local = "127.0.0.1";

    [Fact]
    public void ResolvesInterfaceNameAndValidatesLocalAddressAndFamily()
    {
        var loopback = NetworkBinding.GetAddresses().First(x => x.Address.Equals(IPAddress.Loopback));
        Assert.Equal(IPAddress.Loopback, NetworkBinding.Resolve(loopback.Name, AllowedAddressFamily.Ipv4));
        Assert.Equal(IPAddress.Loopback, NetworkBinding.Resolve(" 127.0.0.1 ", AllowedAddressFamily.System));
        Assert.Null(NetworkBinding.Resolve(Local, AllowedAddressFamily.Ipv6));
        Assert.Null(NetworkBinding.Resolve("::1", AllowedAddressFamily.Ipv4));
        Assert.Null(NetworkBinding.Resolve("0.0.0.0", AllowedAddressFamily.Any));
        Assert.Null(NetworkBinding.ResolveRequired("  ", AllowedAddressFamily.Any));
        Assert.Throws<InvalidOperationException>(() => NetworkBinding.ResolveRequired(MissingAdapter, AllowedAddressFamily.Any));
    }

    [Fact]
    public void SaveValidatesBeforeChangingTheSessionAndCanClearTheBinding()
    {
        using var logger = new LoggerConfiguration().CreateLogger();
        using var session = new RecorderSession(logger, new WorkDirectoryStore(logger, Temp("state")));
        var work = Directory.CreateDirectory(Temp("work")).FullName;
        var file = Path.Combine(work, "config.json");
        Assert.True(session.Load(work, false).Success);
        Assert.True(session.SaveAdvancedSettings(" 127.0.0.1 ", AllowedAddressFamily.Ipv4, out var error));
        Assert.Null(error);
        var saved = ConfigParser.LoadFromFile(file)!.Global;
        Assert.Equal(Local, saved.NetworkTransportBindAddress);
        Assert.Equal(AllowedAddressFamily.Ipv4, saved.NetworkTransportAllowedAddressFamily);
        var room = new RoomConfig();
        room.SetParent(saved);
        Assert.Equal(Local, room.NetworkTransportBindAddress);

        var previous = File.ReadAllText(file);
        Assert.False(session.SaveAdvancedSettings(MissingAdapter, AllowedAddressFamily.Any, out error));
        Assert.NotNull(error);
        Assert.False(session.SaveAdvancedSettings(Local, AllowedAddressFamily.Ipv6, out error));
        Assert.NotNull(error);
        Assert.Equal(previous, File.ReadAllText(file));
        Assert.Equal(Local, session.GlobalConfig!.NetworkTransportBindAddress);
        Assert.Equal(AllowedAddressFamily.Ipv4, session.GlobalConfig.NetworkTransportAllowedAddressFamily);

        Assert.True(session.SaveAdvancedSettings("  ", AllowedAddressFamily.Any, out error));
        Assert.Null(error);
        Assert.False(ConfigParser.LoadFromFile(file)!.Global.HasNetworkTransportBindAddress);
        Assert.True(string.IsNullOrEmpty(session.GlobalConfig.NetworkTransportBindAddress));
    }

    [WindowsFact]
    public void FailedWriteRestoresOriginalNetworkSettings()
    {
        using var logger = new LoggerConfiguration().CreateLogger();
        using var session = new RecorderSession(logger, new WorkDirectoryStore(logger, Temp("state")));
        var work = Directory.CreateDirectory(Temp("work")).FullName;
        Assert.True(session.Load(work, false).Success);
        Assert.True(session.Save());
        using var locked = File.Open(Path.Combine(work, "config.json"), FileMode.Open, FileAccess.Read, FileShare.Read);
        Assert.False(session.SaveAdvancedSettings(Local, AllowedAddressFamily.Ipv4, out var error));
        Assert.Null(error);
        Assert.Equal(RecorderSession.SaveError, session.StatusMessage);
        Assert.False(session.GlobalConfig!.HasNetworkTransportBindAddress);
        Assert.Equal(AllowedAddressFamily.Any, session.GlobalConfig.NetworkTransportAllowedAddressFamily);
    }

    [Fact]
    public async Task UnavailableBindingNeverFallsBackToAnUnboundConnectionAsync()
    {
        using var listener = StartListener();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var http = new HttpClient(HttpClientWithBindAddress.CreateHandler(MissingAdapter, false));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync($"http://{Local}:{port}/", cts.Token));
        Assert.IsType<InvalidOperationException>(error.GetBaseException());
        using var tcp = new DanmakuTransportTcp(MissingAdapter);
        await Assert.ThrowsAsync<InvalidOperationException>(() => tcp.ConnectAsync(Local, port, AllowedAddressFamily.Any, cts.Token));
        Assert.False(listener.Pending());
    }

    [Fact]
    public async Task TcpDanmakuBindsAndSendsOnLoopbackAsync()
    {
        using var listener = StartListener();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var tcp = new DanmakuTransportTcp(Local);
        var reader = await tcp.ConnectAsync("localhost", ((IPEndPoint)listener.LocalEndpoint).Port, AllowedAddressFamily.Any, cts.Token);
        using var peer = await listener.AcceptTcpClientAsync(cts.Token);
        Assert.Equal(IPAddress.Loopback, ((IPEndPoint)peer.Client.RemoteEndPoint!).Address);
        await tcp.SendAsync(new byte[] { 42 }, 0, 1);
        var payload = new byte[1];
        await peer.GetStream().ReadExactlyAsync(payload, cts.Token);
        Assert.Equal(42, payload[0]);
        await reader.CompleteAsync();
    }

    [Fact]
    public async Task Ipv6OnlyBindsToLoopbackByInterfaceNameAsync()
    {
        if (!Socket.OSSupportsIPv6)
            return;

        var loopback = NetworkBinding.GetAddresses().First(x => x.Address.Equals(IPAddress.IPv6Loopback));
        using var listener = new TcpListener(IPAddress.IPv6Loopback, 0);
        listener.Start();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var tcp = new DanmakuTransportTcp(loopback.Name);
        var reader = await tcp.ConnectAsync("::1", ((IPEndPoint)listener.LocalEndpoint).Port, AllowedAddressFamily.Ipv6, cts.Token);
        using var peer = await listener.AcceptTcpClientAsync(cts.Token);
        Assert.Equal(IPAddress.IPv6Loopback, ((IPEndPoint)peer.Client.RemoteEndPoint!).Address);
        await reader.CompleteAsync();
    }

    [Fact]
    public async Task HttpBindingSelectsMatchingFamilyOnDualStackHostAsync()
    {
        using var listener = StartListener();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var client = new HttpClient(HttpClientWithBindAddress.CreateHandler(Local, false));
        var response = client.GetStringAsync($"http://localhost:{((IPEndPoint)listener.LocalEndpoint).Port}/", cts.Token);
        await AnswerRequestAsync(listener, "GET / HTTP/1.1", cts.Token);
        Assert.Equal("ok", await response);
    }

    [Fact]
    public async Task WebSocketDanmakuHandshakeUsesBoundSocketAsync()
    {
        using var listener = StartListener();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var ws = new DanmakuTransportWebSocket(Local);
        // Deliberately respond with plain HTTP, not a WebSocket upgrade.
        var reply = AnswerRequestAsync(listener, "GET /sub HTTP/1.1", cts.Token);
        await Assert.ThrowsAsync<WebSocketException>(() =>
            ws.ConnectAsync("localhost", ((IPEndPoint)listener.LocalEndpoint).Port, AllowedAddressFamily.Ipv4, cts.Token));
        await reply;
    }

    private static TcpListener StartListener()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return listener;
    }

    private static async Task AnswerRequestAsync(TcpListener listener, string request, CancellationToken token)
    {
        using var peer = await listener.AcceptTcpClientAsync(token);
        Assert.Equal(IPAddress.Loopback, ((IPEndPoint)peer.Client.RemoteEndPoint!).Address);
        using var stream = peer.GetStream();
        using var lines = new StreamReader(stream);
        Assert.Equal(request, await lines.ReadLineAsync(token));
        while (await lines.ReadLineAsync(token) is { Length: > 0 }) { }
        await stream.WriteAsync("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: 2\r\n\r\nok"u8.ToArray(), token);
    }
}
