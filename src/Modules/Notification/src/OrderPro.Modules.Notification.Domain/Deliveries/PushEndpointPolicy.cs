using System.Net;
using System.Net.Sockets;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public static class PushEndpointPolicy
{
    public static Result<Uri> Validate(string endpoint)
    {
        if (!Uri.TryCreate((endpoint ?? string.Empty).Trim(), UriKind.Absolute, out Uri? uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            return Result.Failure<Uri>(NotificationErrors.InvalidPayload);
        }

        if (uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6
            && IPAddress.TryParse(uri.Host, out IPAddress? literal)
            && IsBlocked(literal))
        {
            return Result.Failure<Uri>(NotificationErrors.InvalidPayload);
        }

        return uri;
    }

    public static Result<Uri> ValidateResolved(Uri endpoint, IReadOnlyList<IPAddress> addresses)
    {
        Result<Uri> shape = Validate(endpoint.AbsoluteUri);
        if (shape.IsFailure)
        {
            return shape;
        }

        if (addresses.Count == 0 || addresses.Any(IsBlocked))
        {
            return Result.Failure<Uri>(NotificationErrors.InvalidPayload);
        }

        return endpoint;
    }

    public static bool IsBlocked(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)
            || address.Equals(IPAddress.Any)
            || address.Equals(IPAddress.IPv6Any)
            || address.IsIPv6LinkLocal
            || address.IsIPv6Multicast)
        {
            return true;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return IsBlocked(address.MapToIPv4());
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            byte[] bytes = address.GetAddressBytes();
            return bytes[0] is 0xFC or 0xFD or 0xFF
                || bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0xC0;
        }

        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return true;
        }

        byte[] v4 = address.GetAddressBytes();
        return v4[0] == 0
            || v4[0] == 10
            || v4[0] == 127
            || v4[0] == 169 && v4[1] == 254
            || v4[0] == 172 && v4[1] is >= 16 and <= 31
            || v4[0] == 192 && v4[1] == 168
            || v4[0] >= 224;
    }
}
