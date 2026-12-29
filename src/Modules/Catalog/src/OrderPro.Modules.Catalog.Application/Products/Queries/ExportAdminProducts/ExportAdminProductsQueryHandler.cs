using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;

internal sealed class ExportAdminProductsQueryHandler(IAdminProductQueryRepository repository)
    : IQueryHandler<ExportAdminProductsQuery, IReadOnlyList<ProductExportResponse>>
{
    public async Task<Result<IReadOnlyList<ProductExportResponse>>> Handle(
        ExportAdminProductsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (!TryUnit(request.Unit, out string? unit))
        {
            return Result.Failure<IReadOnlyList<ProductExportResponse>>(ProductErrors.InvalidUnit);
        }

        IReadOnlyList<ProductExportResponse> rows = await repository.ExportAdminProductsAsync(request, term, unit, cancellationToken);

        return Result.Success(rows);
    }

    internal static bool TryUnit(string? raw, out string? unit)
    {
        unit = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        if (!Enum.TryParse(raw.Trim(), true, out ProductUnit parsed) || !Enum.IsDefined(parsed))
        {
            return false;
        }

        unit = parsed.ToString();
        return true;
    }
}
