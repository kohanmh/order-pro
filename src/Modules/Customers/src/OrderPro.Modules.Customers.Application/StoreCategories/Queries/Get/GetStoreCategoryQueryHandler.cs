using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.Get;

internal sealed class GetStoreCategoryQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetStoreCategoryQuery, StoreCategoryDetailResponse>
{
    public async Task<Result<StoreCategoryDetailResponse>> Handle(
        GetStoreCategoryQuery request,
        CancellationToken cancellationToken)
    {
        StoreCategoryDetailRow? row = await repository.GetStoreCategoryAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<StoreCategoryDetailResponse>(StoreCategoryErrors.NotFound(request.Id));
        }

        IReadOnlyList<StoreCategoryRestrictionRow> restrictions = await repository.GetStoreCategoryRestrictionsAsync(request.Id, cancellationToken);

        return new StoreCategoryDetailResponse(
            row.Id,
            row.Name,
            row.DiscountPercent,
            row.IsDefault,
            row.SortOrder,
            restrictions.Where(item => item.Kind == "Payment").Select(item => item.MethodId).ToArray(),
            restrictions.Where(item => item.Kind == "Delivery").Select(item => item.MethodId).ToArray());
    }
}
