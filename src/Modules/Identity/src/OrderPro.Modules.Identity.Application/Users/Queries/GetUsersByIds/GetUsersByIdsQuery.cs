using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;

public sealed record UserLookupResponse(Guid Id, string FirstName, string LastName, string Mobile);

public sealed record GetUsersByIdsQuery(IReadOnlyList<Guid> Ids) : IQuery<IReadOnlyList<UserLookupResponse>>;
