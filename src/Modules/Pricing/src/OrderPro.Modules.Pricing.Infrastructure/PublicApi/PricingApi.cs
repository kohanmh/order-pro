using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.ImportVendorPrices;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ImportVendorProducts;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Pricing.Infrastructure.PublicApi;

internal sealed class PricingApi(ISender sender, ILogger<PricingApi> logger) : IPricingApi
{
    public async Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
        ImportPricingVendorProductsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportPricingVendorProductsResponse([]);
        }

        var command = new ImportVendorProductsCommand(
            [.. request.Items.Select(item => new ImportVendorProductItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                VendorBranchId: item.VendorBranchId,
                ProductId: item.ProductId,
                VendorSku: item.VendorSku,
                MinimumQuantity: item.MinimumQuantity,
                IsActive: item.IsActive))]);

        Result<ImportVendorProductsResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi ImportVendorProductsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportPricingVendorProductsResponse(
                [.. request.Items.Select(item => new ImportPricingVendorProductItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportPricingVendorProductsResponse(
            [.. result.Value.Results.Select(item => new ImportPricingVendorProductItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }

    public async Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
        ImportPricingVendorPricesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportPricingVendorPricesResponse([]);
        }

        var command = new ImportVendorPricesCommand(
            [.. request.Items.Select(item => new ImportVendorPriceItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                VendorProductId: item.VendorProductId,
                CustomerId: item.CustomerId,
                StoreId: item.StoreId,
                MinimumQuantity: item.MinimumQuantity,
                Price: item.Price,
                UnitCost: item.UnitCost,
                ValidFromUtc: item.ValidFromUtc,
                ValidUntilUtc: item.ValidUntilUtc,
                IsActive: item.IsActive,
                CreatedByUserId: item.CreatedByUserId))]);

        Result<ImportVendorPricesResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi ImportVendorPricesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportPricingVendorPricesResponse(
                [.. request.Items.Select(item => new ImportPricingVendorPriceItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportPricingVendorPricesResponse(
            [.. result.Value.Results.Select(item => new ImportPricingVendorPriceItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }
}
