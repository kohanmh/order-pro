using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetStoreCategoriesByIds;

internal sealed class GetStoreCategoriesByIdsQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetStoreCategoriesByIdsQuery, IReadOnlyList<CategoryNameResponse>>
{
    public async Task<Result<IReadOnlyList<CategoryNameResponse>>> Handle(
        GetStoreCategoriesByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<CategoryNameResponse>();
        }

        IReadOnlyList<CategoryNameResponse> rows = await repository.GetStoreCategoriesByIdsAsync(ids, cancellationToken);
        return Result.Success(rows);
    }
}
