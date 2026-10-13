namespace OrderPro.Modules.Identity.Presentation.Auth;

internal static class AuthClients
{
    public const string Admin = "admin";
    public const string Customer = "customer";
    public const string Sales = "sales";
    public const string Driver = "driver";

    public static bool TryRead(HttpRequest request, out string clientId)
    {
        clientId = request.Headers["clientId"].FirstOrDefault()?.Trim() ?? string.Empty;
        return clientId is Admin or Customer or Sales or Driver;
    }

    public static IResult InvalidClient() => Results.BadRequest(new
    {
        Code = "Identity.InvalidClientId",
        Message = "clientId is required or is invalid."
    });
}
