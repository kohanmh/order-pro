using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProductSelection;

internal sealed class GetAdminProductSelectionQueryHandler(IAdminProductQueryRepository repository)
    : IQueryHandler<GetAdminProductSelectionQuery, IReadOnlyList<ProductSelectionResponse>>
{
    public async Task<Result<IReadOnlyList<ProductSelectionResponse>>> Handle(
        GetAdminProductSelectionQuery request,
        CancellationToken cancellationToken)
    {
        if (!ExportAdminProductsQueryHandler.TryUnit(request.Unit, out string? unit))
        {
            return Result.Failure<IReadOnlyList<ProductSelectionResponse>>(ProductErrors.InvalidUnit);
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);

        IReadOnlyList<SelectionRow> rows = await repository.GetAdminProductSelectionAsync(request, term, unit, cancellationToken);

        return rows
            .Select(row => new ProductSelectionResponse(row.Id, Convert.ToBase64String(row.RowVersion ?? [])))
            .ToArray();
    }

    internal sealed record SelectionRow(Guid Id, byte[]? RowVersion);
}
