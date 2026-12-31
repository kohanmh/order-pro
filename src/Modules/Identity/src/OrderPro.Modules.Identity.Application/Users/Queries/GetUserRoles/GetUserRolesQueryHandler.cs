using OrderPro.Modules.Identity.Application.Users.Queries;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserRoles;

internal sealed class GetUserRolesQueryHandler(IUserLookupQueryRepository queries)
    : IQueryHandler<GetUserRolesQuery, IReadOnlyList<UserRoleResponse>>
{
    public async Task<Result<IReadOnlyList<UserRoleResponse>>> Handle(
        GetUserRolesQuery request,
        CancellationToken cancellationToken)
    {



        Guid? userId = await queries.FindIdAsync(request.UserId, cancellationToken);

        if (userId is null)
        {
            return Result.Failure<IReadOnlyList<UserRoleResponse>>(UserErrors.NotFound(request.UserId));
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;



        IReadOnlyList<UserRoleResponse> roles = await queries.GetUserRolesAsync(request.UserId, search, cancellationToken);

        return Result.Success(roles);
    }
}
