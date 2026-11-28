using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;

internal sealed class GetUserProductCategoriesQueryHandler(
    IUserRepository users,
    IUserProductCategoryRepository categories)
    : IQueryHandler<GetUserProductCategoriesQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetUserProductCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        User? user = await users.GetAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<IReadOnlyList<Guid>>(UserErrors.NotFound(request.UserId));
        }

        return Result.Success(await categories.GetCategoryIdsAsync(request.UserId, cancellationToken));
    }
}
