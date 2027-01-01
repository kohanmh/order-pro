using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

internal sealed class GetAdminProductsQueryHandler(
    IAdminProductQueryRepository repository,
    IStorageProvider storage, IPricingQueryApi pricingApi)
    : IQueryHandler<GetAdminProductsQuery, PaginatedResult<ProductAdminResponse>>
{
    public async Task<Result<PaginatedResult<ProductAdminResponse>>> Handle(
        GetAdminProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);
        string? unit = null;
        if (!string.IsNullOrWhiteSpace(request.Unit))
        {
            if (!Enum.TryParse(request.Unit.Trim(), true, out ProductUnit parsedUnit) || !Enum.IsDefined(parsedUnit))
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidUnit);
            }

            unit = parsedUnit.ToString();
        }

        string sortKey = "name";
        bool sortDescending = false;
        if (!string.IsNullOrWhiteSpace(request.SortBy))
        {
            string? resolvedKey = ResolveSortKey(request.SortBy.Trim());
            if (resolvedKey is null)
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidSortField);
            }

            bool? descending = ResolveSortDescending(request.SortDirection);
            if (descending is null)
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidSortDirection);
            }

            sortKey = resolvedKey;
            sortDescending = descending.Value;
        }

        IReadOnlyList<Guid> vendorProductIds = request.VendorId is Guid vendor && vendor != Guid.Empty
            ? await pricingApi.GetActiveProductIdsForVendorAsync(vendor, cancellationToken) : [];
        (int totalCount, IReadOnlyList<ProductAdminRow> rows) = await repository.GetAdminProductsAsync(request, term, normalized, unit, sortKey, sortDescending, page, pageSize, vendorProductIds, cancellationToken);
        List<ProductAdminResponse> items = await ProductAdminComposer.ComposeAsync(rows, storage, pricingApi, cancellationToken);

        return new PaginatedResult<ProductAdminResponse>(items, page, pageSize, totalCount);
    }

    private static string? ResolveSortKey(string sortBy) =>
        sortBy.ToUpperInvariant() switch
        {
            "NAME" => "name",
            "SKU" => "sku",
            "PRICE" => "price",
            "UNIT" => "unit",
            "PACKSIZE" => "packSize",
            "ISACTIVE" => "isActive",
            "BRAND" => "brand",
            "TAXRATE" => "taxRate",
            _ => null
        };

    private static bool? ResolveSortDescending(string? sortDirection) =>
        string.IsNullOrWhiteSpace(sortDirection)
            ? false
            : sortDirection.Trim().ToUpperInvariant() switch
            {
                "ASC" => false,
                "DESC" => true,
                _ => null
            };
}
