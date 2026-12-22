using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Queries.SearchUserIds;

public sealed record SearchUserIdsQuery(string SearchTerm) : IQuery<IReadOnlyList<Guid>>;
