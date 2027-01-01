using System.Data.Common;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class InventoryPublicApiStockClient(IInventoryAssistantApi inventory) : IInventoryStockClient
{
    public async Task<bool> IsInStockAsync(Guid? productId, CancellationToken cancellationToken)
    {
        if (productId is null || productId == Guid.Empty)
        {
            return true;
        }
        try
        {
            Result<InventoryAssistantAvailability> result = await inventory.GetAdminAvailabilityAsync(productId.Value, cancellationToken);
            // Preserve the existing fail-open behavior on an unavailable Inventory dependency.
            return result.IsFailure || result.Value.Available > 0;
        }
        catch (Exception exception) when (exception is HttpRequestException or DbException or TimeoutException)
        {
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return true;
        }
    }
}
