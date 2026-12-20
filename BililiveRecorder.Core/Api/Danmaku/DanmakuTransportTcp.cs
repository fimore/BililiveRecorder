using System;
using System.IO;
using System.IO.Pipelines;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using BililiveRecorder.Core.Config;
using Nerdbank.Streams;

namespace BililiveRecorder.Core.Api.Danmaku
{
    internal class DanmakuTransportTcp : IDanmakuTransport
    {
        private static readonly Random random = new Random();
        private Stream? stream;
        private readonly string? bindAddress;

        public DanmakuTransportTcp(string? bindAddress = null)
        {
            this.bindAddress = bindAddress;
        }

        public async Task<PipeReader> ConnectAsync(string host, int port, AllowedAddressFamily allowedAddressFamily, CancellationToken cancellationToken)
        {
            if (this.stream is not null)
                throw new InvalidOperationException("Tcp socket is connected.");

            var localAddress = NetworkBinding.ResolveRequired(this.bindAddress, allowedAddressFamily);
            if (localAddress is null && allowedAddressFamily is AllowedAddressFamily.System or AllowedAddressFamily.Any)
                return await ConnectToAsync(null).ConfigureAwait(false);

#if NET8_0_OR_GREATER
            var ips = await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
#else
            var ips = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
#endif
            var filtered = ips.Where(ip => NetworkBinding.Matches(ip, allowedAddressFamily)
                && (localAddress is null || ip.AddressFamily == localAddress.AddressFamily)).ToArray();
            if (filtered.Length == 0)
                throw new InvalidOperationException("DNS did not return any IP addresses matching the allowed address family.");

            int startIndex;
            lock (random)
                startIndex = random.Next(filtered.Length);

            SocketException? lastException = null;
            for (var i = 0; i < filtered.Length; i++)
            {
                try
                {
                    return await ConnectToAsync(filtered[(startIndex + i) % filtered.Length]).ConfigureAwait(false);
                }
                catch (SocketException ex)
                {
                    lastException = ex;
                }
            }

            throw new InvalidOperationException("Failed to connect to any resolved IP address.", lastException);

            async Task<PipeReader> ConnectToAsync(IPAddress? ip)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Each retry needs a fresh, explicitly bound socket of the right family.
                var tcp = ip is null ? new TcpClient() : new TcpClient(ip.AddressFamily);
                try
                {
                    if (localAddress is not null)
                        tcp.Client.Bind(new IPEndPoint(localAddress, 0));
#if NET8_0_OR_GREATER
                    if (ip is null)
                        await tcp.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
                    else
                        await tcp.ConnectAsync(ip, port, cancellationToken).ConfigureAwait(false);
#else
                    if (ip is null)
                        await tcp.ConnectAsync(host, port).ConfigureAwait(false);
                    else
                        await tcp.ConnectAsync(ip, port).ConfigureAwait(false);
#endif
                    this.stream = tcp.GetStream();
                    return this.stream.UsePipeReader();
                }
                catch
                {
                    tcp.Dispose();
                    throw;
                }
            }
        }

        public void Dispose() => this.stream?.Dispose();

        public async Task SendAsync(byte[] buffer, int offset, int count)
        {
            if (this.stream is not { } s)
                return;

            await s.WriteAsync(buffer, offset, count).ConfigureAwait(false);
            await s.FlushAsync().ConfigureAwait(false);
        }
    }
}
