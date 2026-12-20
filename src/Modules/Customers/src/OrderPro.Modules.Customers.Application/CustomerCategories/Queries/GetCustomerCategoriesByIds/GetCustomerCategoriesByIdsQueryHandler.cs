using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;

internal sealed class GetCustomerCategoriesByIdsQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetCustomerCategoriesByIdsQuery, IReadOnlyList<CategoryNameResponse>>
{
    public async Task<Result<IReadOnlyList<CategoryNameResponse>>> Handle(
        GetCustomerCategoriesByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<CategoryNameResponse>();
        }

        IReadOnlyList<CategoryNameResponse> rows = await repository.GetCustomerCategoriesByIdsAsync(ids, cancellationToken);
        return Result.Success(rows);
    }
}
