
using OrderPro.Modules.Identity.Domain.Otps;
namespace OrderPro.Modules.Identity.Domain.Sessions;

public static class SessionErrors
{
    public static readonly Error InvalidStart =
        Error.Problem("Sessions.InvalidStart", "The session could not be started with the provided token data.");

    public static readonly Error NotFound =
        Error.NotFound("Sessions.NotFound", "The session was not found.");

    public static readonly Error NotActive =
        Error.Unauthorized("Sessions.NotActive", "The session is not active.");
}
