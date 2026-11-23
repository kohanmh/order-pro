namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserSummary;

public sealed record UserSummaryResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Status);
