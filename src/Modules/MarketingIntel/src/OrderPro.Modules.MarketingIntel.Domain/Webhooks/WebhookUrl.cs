namespace OrderPro.Modules.MarketingIntel.Domain.Webhooks;

public static class WebhookUrl
{
    public static bool IsPublicHttps(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        if (uri.Port is not (443 or -1))
        {
            return false;
        }

        string host = uri.Host;
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host is "127.0.0.1" or "::1")
        {
            return false;
        }

        if (System.Net.IPAddress.TryParse(host, out System.Net.IPAddress? address)
            && (System.Net.IPAddress.IsLoopback(address) || IsPrivate(address)))
        {
            return false;
        }

        return true;
    }

    private static bool IsPrivate(System.Net.IPAddress address)
    {
        byte[] bytes = address.GetAddressBytes();
        if (bytes.Length != 4)
        {
            return false;
        }

        return bytes[0] == 10
            || bytes[0] == 192 && bytes[1] == 168
            || bytes[0] == 172 && bytes[1] is >= 16 and <= 31;
    }
}
