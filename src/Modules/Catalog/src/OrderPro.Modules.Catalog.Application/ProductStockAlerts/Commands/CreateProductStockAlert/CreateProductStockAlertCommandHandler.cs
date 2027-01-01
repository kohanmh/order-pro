using MediatR;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetPermittedProductIds;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.ProductStockAlerts.Commands.CreateProductStockAlert;

internal sealed class CreateProductStockAlertCommandHandler(
    IProductStockAlertCommandRepository alerts,
    IProductCommandRepository products,
    ICustomerStoreAccessApi customerApi,
    ICustomerDirectoryApi customerDirectory,
    IPricingAvailabilityApi pricingApi,
    IInventoryAvailabilityApi inventoryApi,
    ISender sender,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateProductStockAlertCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateProductStockAlertCommand request, CancellationToken cancellationToken)
    {
        Result<ProductStockAlert> creation = ProductStockAlert.Create(
            request.UserId, request.CustomerId, request.StoreId, request.VendorProductId, clock.UtcNow);
        if (creation.IsFailure)
        {
            return Result.Failure<Guid>(creation.Error);
        }

        CustomerStorefrontAudienceLookup storefront = await customerApi.GetStorefrontAudienceAsync(
            request.UserId, request.CustomerId, request.StoreId, cancellationToken);
        if (storefront is not { Status: CustomerStorefrontAudienceStatus.Accessible, Audience: { } scope })
        {
            return Result.Failure<Guid>(storefront.Status switch
            {
                CustomerStorefrontAudienceStatus.CustomerNotFound => ProductErrors.CustomerNotFound(request.CustomerId),
                CustomerStorefrontAudienceStatus.Unavailable => HomepageSectionErrors.AudienceUnavailable,
                _ => ProductStockAlertErrors.StoreUnavailable
            });
        }

        if (await ExistsPendingAsync(request, cancellationToken))
        {
            return Result.Failure<Guid>(ProductStockAlertErrors.AlreadyRequested);
        }

        Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
            await customerDirectory.GetStoreVendorBranchesAsync(scope.StoreId, cancellationToken);
        if (mappings.IsFailure)
        {
            return Result.Failure<Guid>(ProductErrors.SupplyScopeUnavailable);
        }

        Guid[] branches = [.. mappings.Value.Select(branch => branch.VendorBranchId).Where(id => id != Guid.Empty)];
        PricingActiveBranchProduct? offer = await pricingApi.GetActiveBranchProductAsync(
            request.VendorProductId, branches, cancellationToken);
        if (offer is null
            || !mappings.Value.Any(branch =>
                branch.VendorBranchId == offer.VendorBranchId && branch.VendorId == offer.VendorId))
        {
            return Result.Failure<Guid>(ProductStockAlertErrors.OfferUnavailable);
        }

        Product? product = await products.GetForUpdateAsync(offer.ProductId, cancellationToken);
        if (product?.VendorID != offer.VendorId)
        {
            return Result.Failure<Guid>(ProductStockAlertErrors.OfferUnavailable);
        }
        if (product is not { IsActive: true } || !CatalogPresentationPolicy.AudienceMatches(
                product.AudienceRestrictions.Where(item => item.Kind == CatalogAudienceKind.CustomerCategory).Select(item => item.AudienceId).ToHashSet(),
                product.AudienceRestrictions.Where(item => item.Kind == CatalogAudienceKind.StoreCategory).Select(item => item.AudienceId).ToHashSet(),
                scope.CustomerCategoryIds.ToHashSet(),
                scope.StoreCategoryIds.ToHashSet()))
        {
            return Result.Failure<Guid>(ProductStockAlertErrors.OfferUnavailable);
        }

        Result<IReadOnlyList<Guid>> permitted = await sender.Send(
            new GetPermittedProductIdsQuery([product.Id], request.UserId), cancellationToken);
        if (permitted.IsFailure)
        {
            return Result.Failure<Guid>(permitted.Error);
        }

        int vendorMinimum = offer.MinimumQuantity ?? 0;
        if (!permitted.Value.Contains(product.Id)
            || !CatalogPresentationPolicy.OfferCanBeOrdered(product, vendorMinimum, matchingBranch: true, hasAvailableStock: true))
        {
            return Result.Failure<Guid>(ProductStockAlertErrors.OfferUnavailable);
        }

        Result<decimal> stock = await inventoryApi.GetAvailableQuantityAsync(
            product.Id, scope.StoreId, offer.VendorBranchId, cancellationToken);
        if (stock.IsFailure)
        {
            return Result.Failure<Guid>(stock.Error);
        }

        int minimum = Product.FirstPackMultiple(Math.Max(product.MinOrderQuantity, vendorMinimum), product.PackSize);
        if (stock.Value >= minimum)
        {
            return Result.Failure<Guid>(ProductStockAlertErrors.AlreadyAvailable);
        }

        alerts.Add(creation.Value);
        Result saved = await unitOfWork.SaveAsync(
            ProductStockAlertErrors.SaveConflict, ProductStockAlertErrors.SaveConflict, cancellationToken);
        if (saved.IsSuccess)
        {
            return creation.Value.Id;
        }

        unitOfWork.ClearChanges();
        return Result.Failure<Guid>(await ExistsPendingAsync(request, cancellationToken)
            ? ProductStockAlertErrors.AlreadyRequested
            : saved.Error);
    }

    private Task<bool> ExistsPendingAsync(CreateProductStockAlertCommand request, CancellationToken cancellationToken) =>
        alerts.ExistsPendingAsync(
            request.UserId, request.CustomerId, request.StoreId, request.VendorProductId, cancellationToken);
}
