using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Queries.SearchUsers;

public sealed record SearchUsersQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    string? Role) : IQuery<SearchUsersResponse>;
