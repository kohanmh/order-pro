using OrderPro.Modules.Identity.Domain.Sessions;

namespace OrderPro.Modules.Identity.Application.Sessions;

internal static class SessionClientMapping
{
    public static ClientType FromAuthClientId(string clientId) =>
        string.Equals(clientId, "admin", StringComparison.OrdinalIgnoreCase)
            ? ClientType.Web
            : ClientType.Mobile;
}
