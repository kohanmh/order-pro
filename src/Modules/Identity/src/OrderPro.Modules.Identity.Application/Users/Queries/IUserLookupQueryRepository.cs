using OrderPro.Modules.Identity.Application.Users.Queries.SearchUsers;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserRoles;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserPermissions;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserSummary;
using OrderPro.Modules.Identity.Application.Users.Queries.SearchUserIds;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;

namespace OrderPro.Modules.Identity.Application.Users.Queries;

internal interface IUserLookupQueryRepository : IQueryRepository
{
    Task<UserResponse?> GetUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetPermissionsAsync(string identityId, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserLookupResponse>> GetUsersByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken);

    Task<UserSummaryResponse?> GetSummaryAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> SearchIdsAsync(string term, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<UserItemResponse> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken);

    Task<Guid?> FindIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserRoleResponse>> GetUserRolesAsync(Guid userId, string? search, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserRow>> SearchUsersAsync(string? search, DateTime? createdAt, Guid? id, int? application, int allApplication, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetCategoryIdsAsync(Guid userId, CancellationToken cancellationToken);
}
