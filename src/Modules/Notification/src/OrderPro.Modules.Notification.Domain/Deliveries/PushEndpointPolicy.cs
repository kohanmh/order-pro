using System.Net;
using System.Net.Sockets;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public static class PushEndpointPolicy
{
    public static Result<Uri> Validate(string endpoint)
    {
        if (!Uri.TryCreate((endpoint ?? string.Empty).Trim(), UriKind.Absolute, out Uri? uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.HostNameType is UriHostNameType.IPv6)
        {
            return Result.Failure<Uri>(NotificationErrors.InvalidPayload);
        }

        if (uri.HostNameType == UriHostNameType.IPv4
            && IPAddress.TryParse(uri.Host, out IPAddress? literal)
            && IsBlocked(literal))
        {
            return Result.Failure<Uri>(NotificationErrors.InvalidPayload);
        }

        return uri;
    }

    public static bool IsBlocked(IPAddress address)
    {
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
        {
            return true;
        }

        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return true;
        }

        byte[] bytes = address.GetAddressBytes();
        return bytes[0] == 10
            || bytes[0] == 127
            || bytes[0] == 169 && bytes[1] == 254
            || bytes[0] == 172 && bytes[1] is >= 16 and <= 31
            || bytes[0] == 192 && bytes[1] == 168;
    }
}
