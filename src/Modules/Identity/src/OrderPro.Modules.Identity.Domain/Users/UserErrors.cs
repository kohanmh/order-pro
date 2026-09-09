using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Users;

public static class UserErrors
{
    public static Error NotFound(Guid userId) =>
    Error.NotFound("Users.NotFound", $"The user with the identifier {userId} not found");

    public static Error NotFound(string identityId) =>
        Error.NotFound("Users.NotFound", $"The user with the IDP identifier {identityId} not found");

    public static Error EmptyUsernameOrPassword =>
        Error.NotFound("Authentication.EmptyCredentials", "Username or password nannot be empty");

    public static Error InvalidCredentials =>
        Error.NotFound("Authentication.InvalidCredentials", "Username or password is incorrect.");
}
