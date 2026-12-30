using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipt;

internal sealed class GetPurchaseReceiptQueryHandler(
    IPurchaseReceiptsQueryRepository repository,
    ICatalogProductDirectoryApi catalog,
    IPricingVendorDirectoryApi pricingApi)
    : IQueryHandler<GetPurchaseReceiptQuery, PurchaseReceiptDetailResponse>
{
    public async Task<Result<PurchaseReceiptDetailResponse>> Handle(
        GetPurchaseReceiptQuery request,
        CancellationToken cancellationToken)
    {

        PurchaseReceiptMapping.ReceiptRow? header =
            await repository.GetPurchaseReceiptHeaderAsync(request.ReceiptId, cancellationToken);

        if (header is null)
        {
            return Result.Failure<PurchaseReceiptDetailResponse>(InventoryDocumentErrors.ReceiptNotFound(request.ReceiptId));
        }

        // SQL `date` maps to DateTime with Dapper; DateOnly on the response DTO throws.

        List<LineRow> lineRows = await repository.GetPurchaseReceiptLinesAsync(request.ReceiptId, cancellationToken);

        Guid[] productIds = [.. lineRows.Select(row => row.ProductId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, CatalogProductLookupItem> products = productIds.Length == 0
            ? []
            : (await catalog.LookupProductsAsync(productIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        Dictionary<Guid, string> branchNames = [];
        if (header.VendorBranchId != Guid.Empty)
        {
            IReadOnlyList<PricingVendorBranchLookup> branches =
                await pricingApi.LookupVendorBranchesAsync([header.VendorBranchId], cancellationToken);
            PricingVendorBranchLookup? branch = branches.FirstOrDefault(item => item.Id == header.VendorBranchId);
            if (branch is not null)
            {
                branchNames[branch.Id] = branch.Name;
            }
        }

        List<PurchaseReceiptLineResponse> lines =
        [
            .. lineRows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out CatalogProductLookupItem? product);
                return new PurchaseReceiptLineResponse(
                    row.Id,
                    row.ProductId,
                    row.Quantity,
                    row.LotNumber,
                    row.ManufacturedAt.HasValue ? DateOnly.FromDateTime(row.ManufacturedAt.Value) : null,
                    row.ExpiresAt.HasValue ? DateOnly.FromDateTime(row.ExpiresAt.Value) : null,
                    row.UnitCost,
                    new PurchaseReceiptNamedRef(row.ProductId, product?.Name ?? string.Empty));
            }),
        ];

        return new PurchaseReceiptDetailResponse(
            PurchaseReceiptMapping.Map(header, replayed: false, branchNames),
            lines);
    }

    internal sealed record LineRow(
        Guid Id,
        Guid ProductId,
        decimal Quantity,
        string LotNumber,
        DateTime? ManufacturedAt,
        DateTime? ExpiresAt,
        decimal UnitCost);
}
