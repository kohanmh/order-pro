using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;

internal sealed class GetAdminProductQueryHandler(
    IAdminProductQueryRepository repository,
    ICustomerDirectoryApi customerApi,
    IStorageProvider storage)
    : IQueryHandler<GetAdminProductQuery, ProductAdminDetailResponse>
{
    public async Task<Result<ProductAdminDetailResponse>> Handle(
        GetAdminProductQuery request,
        CancellationToken cancellationToken)
    {
        DetailRow? row = await repository.LoadAdminProductAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<ProductAdminDetailResponse>(ProductErrors.NotFound(request.Id));
        }

        IReadOnlyList<CategoryChainRow> categoryChains = await repository.LoadAdminProductCategoriesAsync(request.Id, cancellationToken);
        // Assigned leaf ids stay on categoryIds for write/hydrate; productCategories
        // expands L1 → L2 → L3 so admin detail shows the full selected path.
        Guid[] assignedCategoryIds = [.. categoryChains.Select(item => item.Id).Distinct()];
        List<ProductAdminNamedRef> productCategories = ExpandCategoryPath(categoryChains);

        IReadOnlyList<AudienceRow> audienceRows = await repository.LoadAdminProductAudienceAsync(request.Id, cancellationToken);

        Guid[] customerCategoryIds = [.. audienceRows
            .Where(item => item.Kind == "CustomerCategory")
            .Select(item => item.AudienceId)
            .Distinct()];
        Guid[] storeCategoryIds = [.. audienceRows
            .Where(item => item.Kind == "StoreCategory")
            .Select(item => item.AudienceId)
            .Distinct()];

        IReadOnlyDictionary<Guid, string> customerNames =
            await customerApi.GetCustomerCategoryNamesAsync(customerCategoryIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> storeNames =
            await customerApi.GetStoreCategoryNamesAsync(storeCategoryIds, cancellationToken);

        Dictionary<Guid, ProductEffectiveTaxResponse> effectiveTaxes = await ProductEffectiveTaxLoader.LoadAsync(
            repository,
            [new ProductTaxInput(row.Id, row.TaxRateId, assignedCategoryIds)],
            cancellationToken);

        IReadOnlyList<ProductImageCardResponse> images = await repository.LoadAdminProductImagesAsync(request.Id, cancellationToken);
        images = [.. images.Select(image => image with { ImagePath = storage.ToPublicPath(image.ImagePath) })];

        return new ProductAdminDetailResponse(
            row.Id,
            row.Name,
            row.Slug,
            row.Sku,
            row.Barcode ?? string.Empty,
            row.Description ?? string.Empty,
            row.Unit,
            row.MinOrderQuantity,
            row.MaxOrderQuantity,
            row.PackSize,
            row.PiecesPerCarton,
            row.BasePrice,
            row.IsActive,
            row.IsFeatured,
            row.SortOrder,
            row.OutsourceId,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []),
            row.BrandId is Guid brandId
                ? new ProductAdminNamedRef(brandId, row.BrandName ?? string.Empty)
                : null,
            row.TaxRateId is Guid taxRateId
                ? new ProductAdminNamedRef(taxRateId, row.TaxRateName ?? string.Empty)
                : null,
            productCategories,
            MapNamed(customerCategoryIds, customerNames),
            MapNamed(storeCategoryIds, storeNames),
            effectiveTaxes.GetValueOrDefault(row.Id),
            images,
            row.VendorId);
    }

    private static List<ProductAdminNamedRef> ExpandCategoryPath(IReadOnlyList<CategoryChainRow> chains)
    {
        var path = new List<ProductAdminNamedRef>();
        var seen = new HashSet<Guid>();

        void Add(Guid? id, string? name)
        {
            if (id is not Guid value || value == Guid.Empty || !seen.Add(value))
            {
                return;
            }

            path.Add(new ProductAdminNamedRef(value, name ?? string.Empty));
        }

        foreach (CategoryChainRow chain in chains)
        {
            // Root → mid → leaf (سطح یک، دو، سه)
            Add(chain.GrandparentId, chain.GrandparentName);
            Add(chain.ParentId, chain.ParentName);
            Add(chain.Id, chain.Name);
        }

        return path;
    }

    private static ProductAdminNamedRef[] MapNamed(
        IReadOnlyList<Guid> ids,
        IReadOnlyDictionary<Guid, string> names) =>
        ids.Select(id => new ProductAdminNamedRef(
            id,
            names.TryGetValue(id, out string? name) ? name : string.Empty)).ToArray();

    internal sealed record CategoryChainRow(
        Guid Id,
        string Name,
        Guid? ParentId,
        string? ParentName,
        Guid? GrandparentId,
        string? GrandparentName);

    internal sealed record DetailRow(
        Guid Id,
        string Name,
        string Slug,
        string Sku,
        string? Barcode,
        Guid? BrandId,
        Guid? TaxRateId,
        string? Description,
        string Unit,
        int MinOrderQuantity,
        int MaxOrderQuantity,
        int PackSize,
        int PiecesPerCarton,
        decimal BasePrice,
        bool IsActive,
        bool IsFeatured,
        int SortOrder,
        string? OutsourceId,
        Guid? VendorId,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion,
        string? BrandName,
        string? TaxRateName);

    internal sealed record AudienceRow(string Kind, Guid AudienceId);
}
