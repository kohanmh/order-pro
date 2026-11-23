namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserSummary;

public sealed record GetUserSummaryQuery(Guid UserId) : IQuery<UserSummaryResponse>;
