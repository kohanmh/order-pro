using OrderPro.Modules.Identity.Application.Users.Queries;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Users.Queries.SearchUsers;

internal sealed class SearchUsersQueryHandler(IUserLookupQueryRepository queries)
    : IQueryHandler<SearchUsersQuery, SearchUsersResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchUsersResponse>> Handle(
        SearchUsersQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = UserSearchCursor.Decode(request.Cursor);
        if (!request.All && !string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchUsersResponse>(UserErrors.InvalidCursor);
        }

        Result<int?> application = ParseApplication(request.Role);
        if (application.IsFailure)
        {
            return Result.Failure<SearchUsersResponse>(application.Error);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;


        DateTime? createdAt = request.All ? null : cursor?.CreatedAt;
        Guid? id = request.All ? null : cursor?.Id;

        var items = (await queries.SearchUsersAsync(search, createdAt, id, application.Value, (int)ApplicationType.All, request.All ? MaxLimit : limit + 1, cancellationToken)).ToList();

        if (request.All)
        {
            return new SearchUsersResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        UserRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new UserSearchCursor(last.CreatedAt, last.Id).Encode()
            : null;

        return new SearchUsersResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchUserResponse Map(UserRow row)
    {
        string name = $"{row.FirstName} {row.LastName}".Trim();
        return new SearchUserResponse(row.Id, name);
    }

    private static Result<int?> ParseApplication(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            return Result.Success<int?>(null);
        }

        return role.Trim().ToLowerInvariant() switch
        {
            "admin" => (int)ApplicationType.Admin,
            "customer" => (int)ApplicationType.Customer,
            "driver" => (int)ApplicationType.Driver,
            "visitor" => (int)ApplicationType.Visitor,
            _ => Result.Failure<int?>(UserErrors.InvalidSearchRole)
        };
    }

}

internal sealed record UserRow(Guid Id, string FirstName, string LastName, DateTime CreatedAt);
