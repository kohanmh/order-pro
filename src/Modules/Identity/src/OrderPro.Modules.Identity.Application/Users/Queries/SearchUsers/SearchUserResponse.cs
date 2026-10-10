namespace OrderPro.Modules.Identity.Application.Users.Queries.SearchUsers;

public sealed record SearchUsersResponse(
    IReadOnlyList<SearchUserResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchUserResponse(
    Guid Id,
    string Name);
