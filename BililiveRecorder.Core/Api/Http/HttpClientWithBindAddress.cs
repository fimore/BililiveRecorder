using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using BililiveRecorder.Core.Config;

namespace BililiveRecorder.Core.Api.Http
{
    internal static class HttpClientWithBindAddress
    {
        /// <summary>
        /// Creates an HttpMessageHandler with a ConnectCallback that binds to the specified local address or interface.
        /// </summary>
        /// <param name="bindAddress">The local IP address or network interface name to bind to. If null or empty, no binding is performed.</param>
        /// <param name="useProxy">Whether to use system proxy.</param>
        /// <param name="allowAutoRedirect">Whether to allow auto redirect. Default is true.</param>
        /// <param name="family">Permitted address family for a bound connection.</param>
        /// <returns>A configured HttpMessageHandler.</returns>
        public static HttpMessageHandler CreateHandler(string? bindAddress, bool useProxy, bool allowAutoRedirect = true,
            AllowedAddressFamily family = AllowedAddressFamily.Any)
        {
#if NET8_0_OR_GREATER
            var handler = new SocketsHttpHandler
            {
                UseProxy = useProxy,
                UseCookies = false,
                AllowAutoRedirect = allowAutoRedirect,
            };

            if (!string.IsNullOrWhiteSpace(bindAddress))
            {
                // Resolve on connection, not on config load: a temporarily offline adapter
                // must neither prevent opening settings nor silently fall back to another NIC.
                handler.ConnectCallback = (context, cancellationToken) =>
                    ConnectWithBindAsync(context, NetworkBinding.ResolveRequired(bindAddress, family)!, cancellationToken);
            }

            return handler;
#else
            return new HttpClientHandler
            {
                UseProxy = useProxy,
                UseCookies = false,
                AllowAutoRedirect = allowAutoRedirect,
            };
#endif
        }

#if NET8_0_OR_GREATER
        private static async ValueTask<System.IO.Stream> ConnectWithBindAsync(
            SocketsHttpConnectionContext context,
            IPAddress localAddress,
            CancellationToken cancellationToken)
        {
            var socket = new Socket(localAddress.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
            {
                NoDelay = true
            };

            try
            {
                socket.Bind(new IPEndPoint(localAddress, 0));
                await socket.ConnectAsync(context.DnsEndPoint, cancellationToken).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
#endif
    }
}
