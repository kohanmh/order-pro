using OrderPro.BuildingBlocks.Application.Composition;
using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Brands.Queries.GetBrands;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductSubstitutes;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.PublicApi;

[ModulePublicApi(typeof(ICatalogStorefrontApi))]
internal sealed class CatalogStorefrontApi(
    ISender sender, ICatalogStorefrontCaller caller, IFieldSalesApi fieldSales, IPricingAvailabilityApi pricing) : ICatalogStorefrontApi
{
    public async Task<Result<IReadOnlyList<CatalogStorefrontCard>>> SearchAsync(
        CatalogStorefrontRequest scope, CatalogStorefrontSearch request, CancellationToken cancellationToken = default)
    {
        Result<FieldSalesVisitorScope?> visitor = await ResolveScopeAsync(scope, true, cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CatalogStorefrontCard>>(visitor.Error);
        }

        Result<PaginatedResult<GetProductsItemResponse>> result = await sender.Send(new GetProductsQuery(
            request.Page, request.PageSize, request.SearchTerm, request.Category, null, null,
            scope.CustomerId, scope.StoreId, scope.UserId, RestrictedIds(visitor.Value), visitor.Value?.VendorBranchId,
            BrandIds: request.BrandIds, VendorIds: request.VendorIds), cancellationToken);
        return result.IsFailure ? Result.Failure<IReadOnlyList<CatalogStorefrontCard>>(result.Error)
            : Result.Success<IReadOnlyList<CatalogStorefrontCard>>([.. result.Value.Items.Select(item =>
                new CatalogStorefrontCard(item.Id, item.Name, item.Brand?.Name, item.Price, item.InStock,
                    null, null, item.DiscountPercent, item.TaxPercent, item.PiecesPerCarton))]);
    }

    public async Task<Result<IReadOnlyList<CatalogStorefrontCard>>> GetByIdsAsync(
        CatalogStorefrontRequest scope, IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default)
    {
        Result<FieldSalesVisitorScope?> visitor = await ResolveScopeAsync(scope, false, cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CatalogStorefrontCard>>(visitor.Error);
        }

        Result<IReadOnlyList<GetProductsByIdsResponse>> result = await sender.Send(new GetProductsByIdsQuery(
            ids, scope.CustomerId, scope.StoreId, scope.UserId, visitor.Value?.VendorBranchId, RestrictedIds(visitor.Value)), cancellationToken);
        return result.IsFailure ? Result.Failure<IReadOnlyList<CatalogStorefrontCard>>(result.Error)
            : Result.Success<IReadOnlyList<CatalogStorefrontCard>>([.. result.Value.Select(item =>
                new CatalogStorefrontCard(item.Id, item.Name, item.Brand?.Name, item.Price, item.InStock,
                    null, item.Barcode, item.DiscountPercent, item.TaxPercent, item.PiecesPerCarton))]);
    }

    public async Task<Result<CatalogStorefrontCard>> GetProductAsync(
        CatalogStorefrontRequest scope, Guid id, CancellationToken cancellationToken = default)
    {
        Result<FieldSalesVisitorScope?> visitor = await ResolveScopeAsync(scope, true, cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<CatalogStorefrontCard>(visitor.Error);
        }

        Result<GetProductItemResponse> result = await sender.Send(new GetProductQuery(
            Id: id, CustomerId: scope.CustomerId, StoreId: scope.StoreId, UserId: scope.UserId,
            VisitorProductIds: RestrictedIds(visitor.Value), VisitorVendorBranchId: visitor.Value?.VendorBranchId), cancellationToken);
        return result.IsFailure ? Result.Failure<CatalogStorefrontCard>(result.Error)
            : new CatalogStorefrontCard(result.Value.Id, result.Value.Name, result.Value.Brand?.Name, result.Value.Price,
                result.Value.InStock, result.Value.IsActive, result.Value.Barcode, result.Value.DiscountPercent,
                result.Value.TaxPercent, result.Value.PiecesPerCarton);
    }

    public async Task<Result<IReadOnlyList<CatalogStorefrontCard>>> GetSubstitutesAsync(
        CatalogStorefrontRequest scope, Guid id, int limit, CancellationToken cancellationToken = default)
    {
        Result<FieldSalesVisitorScope?> visitor = await ResolveScopeAsync(scope, true, cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CatalogStorefrontCard>>(visitor.Error);
        }

        Result<IReadOnlyList<ProductCardResponse>> result = await sender.Send(new GetProductSubstitutesQuery(
            id, limit, scope.CustomerId, scope.StoreId, scope.UserId, visitor.Value?.VendorBranchId, RestrictedIds(visitor.Value)), cancellationToken);
        return result.IsFailure ? Result.Failure<IReadOnlyList<CatalogStorefrontCard>>(result.Error)
            : Result.Success<IReadOnlyList<CatalogStorefrontCard>>([.. result.Value.Select(item =>
                new CatalogStorefrontCard(item.Id, item.Name, item.Brand?.Name, item.Price, item.InStock,
                    item.IsActive, item.Barcode, item.DiscountPercent, item.TaxPercent, item.PiecesPerCarton))]);
    }

    public async Task<Result<IReadOnlyList<CatalogBrandDirectoryItem>>> SearchBrandsAsync(
        Guid userId, string term, CancellationToken cancellationToken = default)
    {
        Result<ClaimsPrincipal> actor = await caller.AuthorizeAsync(userId, true, cancellationToken);
        if (actor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CatalogBrandDirectoryItem>>(actor.Error);
        }

        Result<PaginatedResult<BrandItemResponse>> result = await sender.Send(new GetBrandsQuery(1, 100, term), cancellationToken);
        return result.IsFailure ? Result.Failure<IReadOnlyList<CatalogBrandDirectoryItem>>(result.Error)
            : Result.Success<IReadOnlyList<CatalogBrandDirectoryItem>>([.. result.Value.Items.Select(item => new CatalogBrandDirectoryItem(item.Id, item.Name, item.Slug))]);
    }

    private async Task<Result<FieldSalesVisitorScope?>> ResolveScopeAsync(CatalogStorefrontRequest scope, bool requireRead, CancellationToken cancellationToken)
    {
        Result<ClaimsPrincipal> actor = await caller.AuthorizeAsync(scope.UserId, requireRead, cancellationToken);
        if (actor.IsFailure)
        {
            return Result.Failure<FieldSalesVisitorScope?>(actor.Error);
        }

        if (VisitorStoreSessionContract.TryRead(actor.Value, out VisitorStoreSession session)
            && (scope.CustomerId != session.CustomerId || scope.StoreId != session.StoreId))
        {
            return Result.Failure<FieldSalesVisitorScope?>(Error.Forbidden("Catalog.VisitorStoreForbidden", "Visitor store scope does not match."));
        }

        return await VisitorCatalogScope.ResolveAsync(actor.Value, fieldSales, pricing, cancellationToken);
    }

    private static IReadOnlySet<Guid>? RestrictedIds(FieldSalesVisitorScope? scope) =>
        scope is { Restricted: true } restricted ? restricted.ProductIds : null;
}
