using System.Data.Common;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class InventoryPublicApiStockClient(IInventoryAssistantApi inventory) : IInventoryStockClient
{
    public async Task<InventoryStockCheck> CheckAsync(Guid? productId, CancellationToken cancellationToken)
    {
        if (productId is null || productId == Guid.Empty)
        {
            return new InventoryStockCheck(InventoryStockStatus.ConditionOff, "stock_condition_off");
        }

        try
        {
            Result<InventoryAssistantAvailability> result = await inventory.GetAdminAvailabilityAsync(productId.Value, cancellationToken);
            if (result.IsFailure)
            {
                return result.Error.Type is ErrorType.Forbidden or ErrorType.Unauthorized
                    ? new InventoryStockCheck(InventoryStockStatus.Unauthorized, "stock_unauthorized")
                    : new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_lookup_failed");
            }

            return result.Value.Available > 0
                ? new InventoryStockCheck(InventoryStockStatus.Confirmed, "stock_confirmed")
                : new InventoryStockCheck(InventoryStockStatus.Insufficient, "out_of_stock");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or DbException)
        {
            return new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_lookup_failed");
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            return new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_timeout");
        }
    }
}
