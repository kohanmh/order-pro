using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Pricing.PublicApi;
using CartProductLookup = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.UpsertCartItem;

internal sealed class UpsertCartItemReadModel(
    ICatalogQueryApi catalog,
    IPricingVendorDirectoryApi pricing,
    ICustomerStoreAccessApi customers,
    Guid actorUserId) : ICatalogProductLookupClient, IVendorBranchLookupClient, ICatalogRuleClient, ICustomerRuleClient
{
    async Task<IReadOnlyDictionary<Guid, CartProductLookup>> ICatalogProductLookupClient.GetByIdsAsync(
        IReadOnlyList<Guid> productIds,
        string accessToken,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, CartProductLookup>();
        }

        IReadOnlyList<CatalogProductDisplayLookup> items =
            await catalog.LookupProductDisplaysAsync(ids, cancellationToken);
        return items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    CatalogProductDisplayLookup item = group.First();
                    return new CartProductLookup(item.Id, item.Name, item.Sku, item.Unit, item.DisplayUnit);
                });
    }

    async Task<IReadOnlyDictionary<Guid, VendorBranchLookupItem>> IVendorBranchLookupClient.GetByIdsAsync(
        IReadOnlyList<Guid> vendorBranchIds,
        string accessToken,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. vendorBranchIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, VendorBranchLookupItem>();
        }

        IReadOnlyList<PricingVendorBranchLookup> items =
            await pricing.LookupVendorBranchesAsync(ids, cancellationToken);
        return items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    PricingVendorBranchLookup item = group.First();
                    return new VendorBranchLookupItem(
                        item.Id,
                        item.Name,
                        item.VendorId,
                        item.VendorName,
                        item.IsActive);
                });
    }

    async Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> ICatalogRuleClient.GetManyAsync(
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        if (!storeId.HasValue || storeId.Value == Guid.Empty)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                OrderingErrors.CatalogStoreRequired);
        }

        Result<IReadOnlyList<CatalogProductDiscountFacts>> facts = await CatalogDiscountFactsBatch.LoadAsync(
            catalog,
            productIds,
            customerId,
            storeId.Value,
            actorUserId,
            cancellationToken);
        if (facts.IsFailure)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(facts.Error);
        }

        return facts.Value
            .GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => Map(group.First()));
    }

    async Task<Result<IReadOnlyList<Guid>>> ICatalogRuleClient.GetPermittedProductIdsAsync(
        IReadOnlyList<Guid> productIds,
        string bearer,
        CancellationToken cancellationToken) =>
        await catalog.GetPermittedProductIdsAsync(productIds, actorUserId, cancellationToken);

    async Task<Result<CatalogDiscountFacts>> ICatalogRuleClient.GetAsync(
        Guid productId,
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        if (!storeId.HasValue || storeId.Value == Guid.Empty)
        {
            return Result.Failure<CatalogDiscountFacts>(OrderingErrors.CatalogStoreRequired);
        }

        Result<CatalogProductDiscountFacts> facts = await catalog.GetProductDiscountFactsAsync(
            productId,
            customerId,
            storeId.Value,
            actorUserId,
            cancellationToken);
        return facts.IsFailure
            ? Result.Failure<CatalogDiscountFacts>(facts.Error)
            : Map(facts.Value);
    }

    async Task<Result<CustomerDiscountFacts>> ICustomerRuleClient.GetAsync(
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        CustomerDiscountAudienceLookup lookup = await customers.GetDiscountAudienceAsync(
            actorUserId,
            customerId,
            storeId,
            delegated: false,
            cancellationToken);
        if (!lookup.Succeeded || lookup.Audience is null)
        {
            return Result.Failure<CustomerDiscountFacts>(OrderingErrors.CustomerFactsFailed);
        }

        CustomerDiscountAudience audience = lookup.Audience;
        return new CustomerDiscountFacts(
            audience.CustomerId,
            audience.StoreId,
            audience.CustomerCategoryIds,
            audience.StoreCategoryIds,
            audience.AllowedPaymentMethodIds,
            audience.AllowedDeliveryMethodIds,
            audience.DeliveryAddressSnapshot,
            audience.RecipientName,
            audience.RecipientPhone,
            audience.CustomerName,
            audience.StoreName,
            audience.CustomerNationalCode,
            audience.CustomerEconomicCode,
            audience.CustomerAddress,
            audience.CustomerPostalCode,
            audience.StoreAddress);
    }

    private static CatalogDiscountFacts Map(CatalogProductDiscountFacts facts) =>
        new(
            facts.ProductId,
            facts.ProductName,
            facts.ProductSku,
            facts.Unit,
            facts.MinOrderQuantity,
            facts.MaxOrderQuantity,
            facts.PackSize,
            facts.PiecesPerCarton,
            facts.TaxPercent,
            facts.CategoryIds,
            facts.AllowedPaymentMethodIds,
            facts.AllowedDeliveryMethodIds);
}
