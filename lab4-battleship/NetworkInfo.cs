using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Battleship.Desktop;

public static class NetworkInfo
{
    /// <summary>Адреса этого компьютера в локальной сети: их вводит соперник, чтобы подключиться.</summary>
    public static List<string> LocalAddresses()
    {
        var result = new List<string>();
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                foreach (UnicastIPAddressInformation info in nic.GetIPProperties().UnicastAddresses)
                {
                    if (info.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (System.Net.IPAddress.IsLoopback(info.Address)) continue;
                    result.Add(info.Address.ToString());
                }
            }
        }
        catch (NetworkInformationException)
        {
            // Адреса — только подсказка.
        }
        return result;
    }
}
