using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.Get;

internal sealed class GetCustomerCategoryQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetCustomerCategoryQuery, CustomerCategoryDetailResponse>
{
    public async Task<Result<CustomerCategoryDetailResponse>> Handle(
        GetCustomerCategoryQuery request,
        CancellationToken cancellationToken)
    {
        CustomerCategoryDetailRow? row = await repository.GetCustomerCategoryAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<CustomerCategoryDetailResponse>(CustomerCategoryErrors.NotFound(request.Id));
        }

        return new CustomerCategoryDetailResponse(row.Id,row.Name,row.Slug,row.Description,row.Color,row.SortOrder,row.IsActive,Convert.ToBase64String(row.RowVersion));
    }
}
