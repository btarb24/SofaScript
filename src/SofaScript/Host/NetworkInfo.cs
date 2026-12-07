using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace SofaScript.Host;

public static partial class NetworkInfo
{
    [GeneratedRegex("virtual|vmware|hyper-v|vethernet|vpn|tap-|wintun|wireguard|loopback|bluetooth|private internet access", RegexOptions.IgnoreCase)]
    private static partial Regex VirtualAdapter();

    /// <summary>LAN IPv4 addresses, best candidate first (real Wi-Fi/Ethernet with a gateway).</summary>
    public static List<string> GetLanIPv4()
    {
        var found = new List<(string Ip, int Rank)>();

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up
                || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            {
                continue;
            }

            var props = nic.GetIPProperties();
            bool isVirtual = VirtualAdapter().IsMatch($"{nic.Name} {nic.Description}");
            bool hasGateway = props.GatewayAddresses.Any(g =>
                g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));

            foreach (var address in props.UnicastAddresses)
            {
                if (address.Address.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }

                var ip = address.Address.ToString();
                if (ip.StartsWith("169.254.", StringComparison.Ordinal))
                {
                    continue;
                }

                int rank = (isVirtual ? 100 : 0)
                    + (hasGateway ? 0 : 10)
                    + (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1);
                found.Add((ip, rank));
            }
        }

        return found.OrderBy(f => f.Rank).Select(f => f.Ip).Distinct().ToList();
    }
}
