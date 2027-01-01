using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal sealed record ProductAdminRow(
    Guid Id,
    string Name,
    string Sku,
    string Barcode,
    Guid? BrandId,
    string? BrandName,
    Guid? TaxRateId,
    string? TaxRateName,
    decimal? TaxRatePercent,
    string Unit,
    int PackSize,
    int PiecesPerCarton,
    decimal BasePrice,
    bool IsActive,
    bool IsFeatured,
    byte[] RowVersion,
    string? ImagePath,
    Guid? VendorId);

internal static class ProductAdminComposer
{
    public static async Task<List<ProductAdminResponse>> ComposeAsync(
        IReadOnlyList<ProductAdminRow> rows,
        IStorageProvider storage,
        IPricingQueryApi pricingApi,
        CancellationToken cancellationToken = default)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Dictionary<Guid, IReadOnlyList<ProductAdminVendorResponse>> vendors =
            await VendorsByProductAsync(rows, pricingApi, cancellationToken);

        return rows.Select(row => new ProductAdminResponse(
            row.Id,
            row.Name,
            row.Sku,
            row.Barcode,
            ProductUnitDisplay.ToFa(row.Unit),
            row.PackSize,
            row.BasePrice,
            row.IsActive,
            row.IsFeatured,
            Convert.ToBase64String(row.RowVersion),
            string.IsNullOrWhiteSpace(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath),
            row.BrandId is Guid brandId
                ? new ProductAdminBrandResponse(brandId, row.BrandName ?? string.Empty)
                : null,
            row.TaxRateId is Guid taxRateId
                ? new ProductAdminTaxRateResponse(
                    taxRateId,
                    row.TaxRateName ?? string.Empty,
                    row.TaxRatePercent ?? 0)
                : null,
            vendors[row.Id])).ToList();
    }

    /// <summary>
    /// Owner first, then the other vendors with an active offer by name. Two
    /// batch calls for the whole page, whatever its size.
    /// </summary>
    private static async Task<Dictionary<Guid, IReadOnlyList<ProductAdminVendorResponse>>> VendorsByProductAsync(
        IReadOnlyList<ProductAdminRow> rows,
        IPricingQueryApi pricingApi,
        CancellationToken cancellationToken)
    {
        ILookup<Guid, Guid> offering = (await pricingApi.GetActiveVendorOwnersAsync(
                [.. rows.Select(row => row.Id)],
                cancellationToken))
            .ToLookup(owner => owner.ProductId, owner => owner.VendorId);

        Guid[] vendorIds =
        [
            .. rows.SelectMany(row => offering[row.Id].Append(row.VendorId ?? Guid.Empty))
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        Dictionary<Guid, string> names = [];
        if (vendorIds.Length != 0)
        {
            Result<IReadOnlyList<PricingVendorProfile>> profiles = await pricingApi.LookupVendorProfilesAsync(vendorIds, cancellationToken);
            if (profiles.IsFailure)
            {
                throw new OrderProException(nameof(ProductAdminComposer), profiles.Error);
            }
            names = profiles.Value.ToDictionary(profile => profile.Id, profile => profile.Name);
        }

        return rows.ToDictionary(
            row => row.Id,
            row => (IReadOnlyList<ProductAdminVendorResponse>)
            [
                .. offering[row.Id]
                    .Append(row.VendorId ?? Guid.Empty)
                    .Distinct()
                    .Where(names.ContainsKey)
                    .Select(id => new ProductAdminVendorResponse(id, names[id]))
                    .OrderByDescending(vendor => vendor.Id == row.VendorId)
                    .ThenBy(vendor => vendor.Name, StringComparer.Ordinal)
            ]);
    }
}
