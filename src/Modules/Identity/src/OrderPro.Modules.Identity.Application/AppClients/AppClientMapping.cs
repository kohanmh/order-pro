
using OrderPro.Modules.Identity.Domain;
namespace OrderPro.Modules.Identity.Application.AppClients;

public static class AppClientMapping
{
    public static AppClient FromAuthClientId(string clientId) =>
        (clientId ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "admin" => AppClient.Admin,
            "sales" => AppClient.Sales,
            "driver" => AppClient.Driver,
            _ => AppClient.Customer
        };

    public static string ToApiName(AppClient appClient) =>
        appClient switch
        {
            AppClient.Customer => "customer",
            AppClient.Sales => "sales",
            AppClient.Driver => "driver",
            AppClient.Admin => "admin",
            _ => appClient.ToString().ToLowerInvariant()
        };

    public static bool TryParse(string? value, out AppClient appClient)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Equals("customer", StringComparison.OrdinalIgnoreCase))
        {
            appClient = AppClient.Customer;
            return true;
        }

        if (text.Equals("sales", StringComparison.OrdinalIgnoreCase)
            || text.Equals("visitor", StringComparison.OrdinalIgnoreCase))
        {
            appClient = AppClient.Sales;
            return true;
        }

        if (text.Equals("driver", StringComparison.OrdinalIgnoreCase))
        {
            appClient = AppClient.Driver;
            return true;
        }

        if (text.Equals("admin", StringComparison.OrdinalIgnoreCase))
        {
            appClient = AppClient.Admin;
            return true;
        }

        return Enum.TryParse(text, ignoreCase: true, out appClient) && Enum.IsDefined(appClient);
    }
}
