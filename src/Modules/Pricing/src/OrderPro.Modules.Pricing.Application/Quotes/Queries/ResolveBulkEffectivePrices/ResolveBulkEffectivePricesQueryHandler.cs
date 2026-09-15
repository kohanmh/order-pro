using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
using OrderPro.Modules.Pricing.Domain;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveBulkEffectivePrices;

internal sealed class ResolveBulkEffectivePricesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomersClient customersClient,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<ResolveBulkEffectivePricesQuery, BulkEffectivePriceResponse>
{
    public async Task<Result<BulkEffectivePriceResponse>> Handle(
        ResolveBulkEffectivePricesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Items.Count is 0 or > 500)
        {
            return Result.Failure<BulkEffectivePriceResponse>(PricingErrors.BulkSizeInvalid);
        }

        var scopeCache = new Dictionary<(Guid? CustomerId, Guid? StoreId), Result>();
        foreach (ResolveEffectivePriceItem item in request.Items)
        {
            (Guid? CustomerId, Guid? StoreId) key = (item.CustomerId, item.StoreId);
            if (!scopeCache.TryGetValue(key, out Result scope))
            {
                scope = await customersClient.EnsurePricingScopeAsync(
                    item.CustomerId,
                    item.StoreId,
                    request.AccessToken,
                    cancellationToken);
                scopeCache[key] = scope;
            }

            if (scope.IsFailure)
            {
                return Result.Failure<BulkEffectivePriceResponse>(scope.Error);
            }
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        var values = new List<EffectivePriceResponse>();
        foreach (ResolveEffectivePriceItem item in request.Items)
        {
            DateTime atUtc = item.AtUtc ?? dateTimeProvider.UtcNow;
            EffectivePriceRow? row = await EffectivePriceSql.ResolveAsync(
                connection,
                item.VendorProductId,
                item.Quantity,
                item.CustomerId,
                item.StoreId,
                atUtc);

            if (row is not null)
            {
                values.Add(new EffectivePriceResponse(
                    row.VendorProductId,
                    row.Price,
                    row.UnitCost,
                    "vendor_price",
                    row.Id,
                    row.MinimumQuantity,
                    row.ValidFromUtc,
                    row.ValidUntilUtc));
            }
        }

        return new BulkEffectivePriceResponse(values);
    }
}
