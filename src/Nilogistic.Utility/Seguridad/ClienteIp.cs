using System.Net;
using System.Net.Sockets;

namespace Nilogistic.Utility.Seguridad;

public static class ClienteIp
{
    public static string Clave(IPAddress? ip)
    {
        if (ip is null)
        {
            return "desconocido";
        }

        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return ip.ToString();
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var bytes = ip.GetAddressBytes();
            if (bytes.Length == 16)
            {
                var grupo1 = (ushort)((bytes[0] << 8) | bytes[1]);
                var grupo2 = (ushort)((bytes[2] << 8) | bytes[3]);
                var grupo3 = (ushort)((bytes[4] << 8) | bytes[5]);
                var grupo4 = (ushort)((bytes[6] << 8) | bytes[7]);
                return $"v6:{grupo1:x4}:{grupo2:x4}:{grupo3:x4}:{grupo4:x4}";
            }
        }

        return ip.ToString();
    }

    public static IPAddress? GrupoRed(IPAddress? ip)
    {
        if (ip is null)
        {
            return null;
        }

        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (ip.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return ip;
        }

        var bytes = ip.GetAddressBytes();
        if (bytes.Length != 16)
        {
            return ip;
        }

        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes);
    }

    public static string GrupoCidr(IPAddress? ip)
    {
        if (ip is null)
        {
            return "255.255.255.255/32";
        }

        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return ip + "/32";
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return GrupoRed(ip) + "/64";
        }

        return "255.255.255.255/32";
    }
}
