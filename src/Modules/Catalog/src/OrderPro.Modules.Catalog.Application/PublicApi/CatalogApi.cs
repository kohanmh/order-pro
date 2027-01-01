using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProduct;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategoriesByIds;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Brands.Commands.ImportBrands;
using OrderPro.Modules.Catalog.Application.Categories.Commands.ImportCategories;
using OrderPro.Modules.Catalog.Application.Products.Commands.ImportProductCategories;
using OrderPro.Modules.Catalog.Application.Products.Commands.ImportProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetPermittedProductIds;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;
using OrderPro.Modules.Catalog.Application.Products.Queries.FilterStorefrontCandidateIds;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetActiveOwnedProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionCategoryProductIds;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionStoreProductIds;
using OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductIds;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Catalog.Application.PublicApi;

[ModulePublicApi(typeof(CatalogApi))]
[ModulePublicApi(typeof(ICatalogQueryApi), typeof(CatalogApi))]
[ModulePublicApi(typeof(ICatalogProductDirectoryApi), typeof(CatalogApi))]
[ModulePublicApi(typeof(ICatalogProductAccessApi), typeof(CatalogApi))]
[ModulePublicApi(typeof(ICatalogPromotionApi), typeof(CatalogApi))]
[ModulePublicApi(typeof(ICatalogImportApi), typeof(CatalogApi))]
[ModulePublicApi(typeof(ICatalogLookupApi), typeof(CatalogApi))]
[ModulePublicApi(typeof(ICatalogIntelligenceApi), typeof(CatalogApi))]
internal sealed class CatalogApi(ISender sender, ILogger<CatalogApi> logger) : ICatalogQueryApi, ICatalogImportApi, ICatalogLookupApi, ICatalogIntelligenceApi
{
    public Task<Result<CatalogIntelligencePage>> ListProductsAsync(
        int page, int pageSize, string searchTerm, CancellationToken cancellationToken = default) =>
        ExecuteCompatibilityReadAsync<CatalogIntelligencePage>(async () =>
        {
            Result<PaginatedResult<IntelligenceProductResponse>> result =
                await sender.Send(new GetIntelligenceProductsQuery(page, pageSize, searchTerm), cancellationToken);
            return result.IsFailure
                ? Result.Failure<CatalogIntelligencePage>(result.Error)
                : new CatalogIntelligencePage([.. result.Value.Items.Select(MapIntelligence)], result.Value.Page,
                    result.Value.PageSize, result.Value.TotalCount);
        }, cancellationToken);

    public Task<Result<CatalogIntelligenceProduct>> GetProductAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExecuteCompatibilityReadAsync<CatalogIntelligenceProduct>(async () =>
        {
            Result<IntelligenceProductResponse> result = await sender.Send(new GetIntelligenceProductQuery(id), cancellationToken);
            return result.IsFailure ? Result.Failure<CatalogIntelligenceProduct>(result.Error) : MapIntelligence(result.Value);
        }, cancellationToken);

    private async Task<Result<T>> ExecuteCompatibilityReadAsync<T>(Func<Task<Result<T>>> read, CancellationToken cancellationToken)
    {
        try
        {
            return await read();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(exception, "Catalog compatibility query failed.");
            }
            return Result.Failure<T>(Error.Failure("Catalog.LookupUnavailable", "Catalog lookup is unavailable."));
        }
    }
    private static CatalogIntelligenceProduct MapIntelligence(IntelligenceProductResponse item) =>
        new(item.Id, item.Name, item.Slug, item.Sku, item.BasePrice, item.IsActive, item.CreatedAtUtc);
    public Task<Result<IReadOnlyList<CatalogLookupProduct>>> LookupProductDetailsAsync(
        IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default) =>
        ExecuteCompatibilityReadAsync<IReadOnlyList<CatalogLookupProduct>>(async () =>
        {
            Result<IReadOnlyList<ProductLookupResponse>> result = await sender.Send(new LookupProductsQuery([.. ids]), cancellationToken);
            return result.IsFailure
                ? Result.Failure<IReadOnlyList<CatalogLookupProduct>>(result.Error)
                : Result.Success<IReadOnlyList<CatalogLookupProduct>>([.. result.Value.Select(item =>
                    new CatalogLookupProduct(item.Id, item.Name, item.Sku, item.Barcode, item.Unit, item.DisplayUnit))]);
        }, cancellationToken);

    public Task<Result<IReadOnlyList<CatalogLookupCategory>>> LookupCategoriesAsync(
        IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default) =>
        ExecuteCompatibilityReadAsync<IReadOnlyList<CatalogLookupCategory>>(async () =>
        {
            Result<IReadOnlyList<CategoryLookupResponse>> result = await sender.Send(new GetCategoriesByIdsQuery(ids), cancellationToken);
            return result.IsFailure
                ? Result.Failure<IReadOnlyList<CatalogLookupCategory>>(result.Error)
                : Result.Success<IReadOnlyList<CatalogLookupCategory>>([.. result.Value.Select(item =>
                    new CatalogLookupCategory(item.Id, item.Name, MapCategoryParent(item.Parent)))]);
        }, cancellationToken);

    private static CatalogLookupCategoryParent? MapCategoryParent(CategoryParentLookupResponse? parent) =>
        parent is null ? null : new CatalogLookupCategoryParent(parent.Id, parent.Name, MapCategoryParent(parent.Parent));
    public Task<Result<IReadOnlyList<Guid>>> GetPromotionStoreProductIdsAsync(
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        sender.Send(new GetPromotionStoreProductIdsQuery(
            customerId, storeId, userId), cancellationToken);
    public async Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
        Guid productId,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        Result<ProductDiscountFactsResponse> result = await sender.Send(
            new GetProductDiscountFactsQuery(productId, customerId, storeId, userId),
            cancellationToken);

        return result.IsFailure
            ? Result.Failure<CatalogProductDiscountFacts>(result.Error)
            : Result.Success(ToFacts(result.Value));
    }

    public async Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<ProductDiscountFactsResponse>> result = await sender.Send(
            new GetProductDiscountFactsBatchQuery(productIds, customerId, storeId, userId),
            cancellationToken);
        return result.IsFailure
            ? Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(result.Error)
            : result.Value.Select(ToFacts).ToArray();
    }

    public async Task<Result<IReadOnlyList<Guid>>> GetPermittedProductIdsAsync(
        IReadOnlyList<Guid> productIds,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new GetPermittedProductIdsQuery(productIds, userId),
            cancellationToken);
        return result;
    }

    public Task<Result<IReadOnlyList<Guid>>> GetPromotionCategoryProductIdsAsync(
        IReadOnlyList<Guid> categoryIds,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        sender.Send(new GetPromotionCategoryProductIdsQuery(
            categoryIds, customerId, storeId, userId), cancellationToken);

    public Task<Result<IReadOnlyList<Guid>>> GetPromotionScopedProductIdsAsync(
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        sender.Send(new GetPromotionCategoryProductIdsQuery(
            [], customerId, storeId, userId, productIds), cancellationToken);

    private static CatalogProductDiscountFacts ToFacts(ProductDiscountFactsResponse value) =>
        new(
            value.ProductId,
            value.ProductName,
            value.ProductSku,
            value.Unit,
            value.MinOrderQuantity,
            value.MaxOrderQuantity,
            value.PackSize,
            value.PiecesPerCarton,
            value.TaxPercent,
            value.CategoryIds,
            value.AllowedPaymentMethodIds,
            value.AllowedDeliveryMethodIds,
            value.VendorId);

    public async Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        if (productIds is null || productIds.Count == 0)
        {
            return [];
        }

        Result<IReadOnlyList<ProductLookupItemResponse>> result =
            await sender.Send(new GetProductLookupsQuery(productIds), cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CatalogApi LookupProductsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return
        [
            .. result.Value.Select(item => new CatalogProductLookupItem(
                item.Id,
                item.Name ?? string.Empty,
                item.Sku ?? string.Empty,
                item.MinOrderQuantity <= 0 ? 1 : item.MinOrderQuantity,
                item.MaxOrderQuantity,
                item.PackSize <= 0 ? 1 : item.PackSize,
                item.BasePrice,
                item.TaxPercent,
                DiscountPercent: 0m,
                MaxMarginPercent: 0m,
                VendorId: item.VendorId,
                IsActive: item.IsActive,
                PiecesPerCarton: item.PiecesPerCarton))
        ];
    }

    public async Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LookupProductsResultAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        if (productIds is null || productIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<CatalogProductLookupItem>>([]);
        }

        List<CatalogProductLookupItem> items = [];
        foreach (Guid[] batch in productIds.Where(id => id != Guid.Empty).Distinct().Chunk(500))
        {
            Result<IReadOnlyList<ProductLookupItemResponse>> result =
                await sender.Send(new GetProductLookupsQuery(batch), cancellationToken);
            if (result.IsFailure)
            {
                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError(
                        "CatalogApi LookupProductsResultAsync failed: {ErrorCode} - {ErrorMessage}",
                        result.Error.Code,
                        result.Error.Description);
                }

                return Result.Failure<IReadOnlyList<CatalogProductLookupItem>>(result.Error);
            }

            items.AddRange(result.Value.Select(MapLookup));
        }

        return items;
    }

    public async Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LookupActiveOwnedProductsAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<OwnedProductResponse>> result =
            await sender.Send(new GetActiveOwnedProductsQuery(vendorIds), cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CatalogApi LookupActiveOwnedProductsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return Result.Failure<IReadOnlyList<CatalogProductLookupItem>>(result.Error);
        }

        return Result.Success<IReadOnlyList<CatalogProductLookupItem>>(
        [
            .. result.Value.Select(item => new CatalogProductLookupItem(
                item.Id,
                string.Empty,
                string.Empty,
                item.MinOrderQuantity <= 0 ? 1 : item.MinOrderQuantity,
                item.MaxOrderQuantity,
                item.PackSize <= 0 ? 1 : item.PackSize,
                BasePrice: 0m,
                VendorId: item.VendorId,
                IsActive: item.IsActive))
        ]);
    }

    private static CatalogProductLookupItem MapLookup(ProductLookupItemResponse item) =>
        new(
            item.Id,
            item.Name ?? string.Empty,
            item.Sku ?? string.Empty,
            item.MinOrderQuantity <= 0 ? 1 : item.MinOrderQuantity,
            item.MaxOrderQuantity,
            item.PackSize <= 0 ? 1 : item.PackSize,
            item.BasePrice,
            item.TaxPercent,
            DiscountPercent: 0m,
            MaxMarginPercent: 0m,
            VendorId: item.VendorId,
            IsActive: item.IsActive,
            PiecesPerCarton: item.PiecesPerCarton);

    public Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default) =>
        SearchProductIdsAsync(searchTerm, includeInactive: false, cancellationToken);

    public async Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
        string searchTerm,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<Guid>> result =
            await sender.Send(new SearchProductIdsQuery(searchTerm, includeInactive), cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CatalogApi SearchProductIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return result.Value;
    }

    public async Task<IReadOnlyList<CatalogProductDisplayLookup>> LookupProductDisplaysAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        if (productIds is null || productIds.Count == 0)
        {
            return [];
        }

        Result<IReadOnlyList<ProductLookupResponse>> result =
            await sender.Send(new LookupProductsQuery(productIds), cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CatalogApi LookupProductDisplaysAsync failed: {ErrorCode}",
                    result.Error.Code);
            }

            return [];
        }

        return
        [
            .. result.Value.Select(item => new CatalogProductDisplayLookup(
                item.Id,
                item.Name ?? string.Empty,
                item.Sku ?? string.Empty,
                item.Unit ?? string.Empty,
                item.DisplayUnit ?? string.Empty))
        ];
    }

    public async Task<IReadOnlyList<Guid>> FilterStorefrontCandidateIdsAsync(
        CatalogStorefrontCandidateFilterRequest request,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<Guid>> result = await FilterStorefrontCandidateIdsResultAsync(request, cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CatalogApi FilterStorefrontCandidateIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return result.Value;
    }

    public async Task<Result<IReadOnlyList<Guid>>> FilterStorefrontCandidateIdsResultAsync(
        CatalogStorefrontCandidateFilterRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.ProductIds is null || request.ProductIds.Count == 0 || request.StoreId == Guid.Empty)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new FilterStorefrontCandidateIdsQuery(
                request.ProductIds,
                request.StoreId,
                request.BrandIds,
                request.VendorIds,
                request.CategoryIds,
                request.SortBy,
                request.SortDirection),
            cancellationToken);

        if (result.IsFailure && logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError(
                "CatalogApi FilterStorefrontCandidateIdsResultAsync failed: {ErrorCode} - {ErrorMessage}",
                result.Error.Code,
                result.Error.Description);
        }

        return result;
    }

    public async Task<ImportCatalogProductsResponse> ImportProductsAsync(
        ImportCatalogProductsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportCatalogProductsResponse([]);
        }

        var command = new ImportProductsCommand(
                [.. request.Items.Select(item => new ImportProductItem(
                    Id: item.Id,
                    Action: item.Action,
                    IdempotencyKey: item.IdempotencyKey,
                    Name: item.Name,
                    Slug: item.Slug,
                    Sku: item.Sku,
                    Unit: ProductUnitParser.ToCanonicalName(item.Unit),
                    MinOrderQuantity: item.MinOrderQuantity,
                    MaxOrderQuantity: item.MaxOrderQuantity,
                    PackSize: item.PackSize,
                    PiecesPerCarton: item.PiecesPerCarton,
                    Price: item.Price,
                    Barcode: item.Barcode,
                    Description: item.Description,
                    IsActive: item.IsActive,
                    IsFeatured: item.IsFeatured,
                    SortOrder: item.SortOrder,
                    OutsourceId: item.OutsourceId,
                    VendorId: item.VendorId))]);

        Result<ImportProductsResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError("CatalogApi ImportProductsAsync failed: {ErrorCode} - {ErrorMessage}", result.Error.Code, result.Error.Description);
            }

            return new ImportCatalogProductsResponse(
                [.. request.Items.Select(item => new ImportCatalogProductItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportCatalogProductsResponse(
            [.. result.Value.Results.Select(item => new ImportCatalogProductItemResult(item.Id, item.Succeeded, item.ErrorCode))]);
    }

    public async Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
        ImportCatalogBrandsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportCatalogBrandsResponse([]);
        }
        var command = new ImportBrandsCommand(
                [.. request.Items.Select(item => new ImportBrandItem(
                    Id: item.Id,
                    Action: item.Action,
                    IdempotencyKey: item.IdempotencyKey,
                    Name: item.Name,
                    Slug: item.Slug,
                    LatinName: item.LatinName,
                    ImagePath: item.ImagePath,
                    Priority: item.Priority,
                    IsActive: item.IsActive,
                    IsFavourite: item.IsFavourite,
                    OutSourceId: item.OutSourceId))]);

        Result<ImportBrandsResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError("CatalogApi ImportBrandsAsync failed: {ErrorCode} - {ErrorMessage}", result.Error.Code, result.Error.Description);
            }

            return new ImportCatalogBrandsResponse(
                [.. request.Items.Select(item => new ImportCatalogBrandItemResult(item.Id, false, result.Error.Code))]);
        }

        return new ImportCatalogBrandsResponse([.. result.Value.Results.Select(item => new ImportCatalogBrandItemResult(item.Id, item.Succeeded, item.ErrorCode))]);
    }

    public async Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
        ImportCatalogCategoriesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportCatalogCategoriesResponse([]);
        }

        var command = new ImportCategoriesCommand(
            [.. request.Items.Select(item => new ImportCategoryItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                Name: item.Name,
                Slug: item.Slug,
                ParentId: item.ParentId,
                ImagePath: item.ImagePath,
                SortOrder: item.SortOrder,
                TaxRateId: item.TaxRateId,
                IsActive: item.IsActive))]);

        Result<ImportCategoriesResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CatalogApi ImportCategoriesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportCatalogCategoriesResponse(
                [.. request.Items.Select(item => new ImportCatalogCategoryItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportCatalogCategoriesResponse(
            [.. result.Value.Results.Select(item => new ImportCatalogCategoryItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }

    public async Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
        ImportCatalogProductCategoriesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportCatalogProductCategoriesResponse([]);
        }

        var command = new ImportProductCategoriesCommand(
            [.. request.Items.Select(item => new ImportProductCategoryItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                ProductId: item.ProductId,
                CategoryId: item.CategoryId))]);

        Result<ImportProductCategoriesResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CatalogApi ImportProductCategoriesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportCatalogProductCategoriesResponse(
                [.. request.Items.Select(item => new ImportCatalogProductCategoryItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportCatalogProductCategoriesResponse(
            [.. result.Value.Results.Select(item => new ImportCatalogProductCategoryItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }
}


