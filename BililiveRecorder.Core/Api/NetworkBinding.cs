using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using BililiveRecorder.Core.Config;

namespace BililiveRecorder.Core.Api
{
    /// <summary>Local interface choices shared by the desktop settings and transports.</summary>
    public static class NetworkBinding
    {
        public static IEnumerable<(string Name, string Description, IPAddress Address)> GetAddresses()
        {
            NetworkInterface[] interfaces;
            try { interfaces = NetworkInterface.GetAllNetworkInterfaces(); }
            catch (NetworkInformationException) { yield break; }

            foreach (var nic in interfaces)
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;

                UnicastIPAddressInformationCollection addresses;
                try { addresses = nic.GetIPProperties().UnicastAddresses; }
                catch (NetworkInformationException) { continue; }

                foreach (var address in addresses)
                    yield return (nic.Name, nic.Description, address.Address);
            }
        }

        public static IPAddress? Resolve(string? value, AllowedAddressFamily family)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var name = value!.Trim();
            var addresses = GetAddresses();
            if (IPAddress.TryParse(name, out var ip))
                return Matches(ip, family) && addresses.Any(item => item.Address.Equals(ip)) ? ip : null;

            return addresses.Where(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(item.Description, name, StringComparison.OrdinalIgnoreCase))
                .Select(item => item.Address)
                .Where(address => Matches(address, family))
                .OrderBy(address => address.IsIPv6LinkLocal)
                .ThenBy(address => address.AddressFamily != AddressFamily.InterNetwork)
                .FirstOrDefault();
        }

        internal static bool Matches(IPAddress address, AllowedAddressFamily family) => family switch
        {
            AllowedAddressFamily.Ipv4 => address.AddressFamily == AddressFamily.InterNetwork,
            AllowedAddressFamily.Ipv6 => address.AddressFamily == AddressFamily.InterNetworkV6,
            _ => true,
        };

        internal static IPAddress? ResolveRequired(string? value, AllowedAddressFamily family) =>
            string.IsNullOrWhiteSpace(value) ? null : Resolve(value, family)
                ?? throw new InvalidOperationException("绑定的网卡或本地 IP 不可用，请检查网络连接和允许的 IP 网络类型。");
    }
}
