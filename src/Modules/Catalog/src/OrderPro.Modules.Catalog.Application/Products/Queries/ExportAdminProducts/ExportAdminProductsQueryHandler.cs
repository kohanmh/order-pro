using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;

internal sealed class ExportAdminProductsQueryHandler(IAdminProductQueryRepository repository, IPricingAvailabilityApi pricingApi)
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

        IReadOnlyList<Guid> vendorProductIds = request.VendorId is Guid vendor && vendor != Guid.Empty
            ? await pricingApi.GetActiveProductIdsForVendorAsync(vendor, cancellationToken) : [];
        IReadOnlyList<ProductExportResponse> rows = await repository.ExportAdminProductsAsync(request, term, unit, vendorProductIds, cancellationToken);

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
