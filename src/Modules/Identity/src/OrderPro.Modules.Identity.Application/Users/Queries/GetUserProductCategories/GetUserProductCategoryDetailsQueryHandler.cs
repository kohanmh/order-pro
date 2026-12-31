using OrderPro.Modules.Identity.Application.Users.Queries;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;

internal sealed class GetUserProductCategoryDetailsQueryHandler(
    IUserLookupQueryRepository queries,
    ICatalogCategoryLookup catalog)
    : IQueryHandler<GetUserProductCategoryDetailsQuery, IReadOnlyList<UserProductCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<UserProductCategoryResponse>>> Handle(
        GetUserProductCategoryDetailsQuery request,
        CancellationToken cancellationToken)
    {
        Guid? user = await queries.FindIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<IReadOnlyList<UserProductCategoryResponse>>(UserErrors.NotFound(request.UserId));
        }

        IReadOnlyList<Guid> ids = await queries.GetCategoryIdsAsync(request.UserId, cancellationToken);
        if (ids.Count == 0)
        {
            return Array.Empty<UserProductCategoryResponse>();
        }

        Result<IReadOnlyList<UserProductCategoryResponse>> loaded =
            await catalog.GetByIdsAsync(ids, request.AccessToken, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded;
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return loaded;
        }

        return loaded.Value
            .Where(item =>
                item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (item.Parent?.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToArray();
    }
}
