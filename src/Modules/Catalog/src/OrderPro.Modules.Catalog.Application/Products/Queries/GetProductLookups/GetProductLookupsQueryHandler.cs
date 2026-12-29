using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;

internal sealed class GetProductLookupsQueryHandler(IProductLookupQueryRepository repository)
    : IQueryHandler<GetProductLookupsQuery, IReadOnlyList<ProductLookupItemResponse>>
{
    public async Task<Result<IReadOnlyList<ProductLookupItemResponse>>> Handle(
        GetProductLookupsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductIds is null || request.ProductIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<ProductLookupItemResponse>>([]);
        }

        Guid[] ids = [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<ProductLookupItemResponse>>([]);
        }

        List<ProductLookupItemResponse> rows = await repository.GetProductLookupsAsync(ids, cancellationToken);

        return Result.Success<IReadOnlyList<ProductLookupItemResponse>>(rows);
    }
}
