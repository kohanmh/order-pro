using System.Text.Json;
using OrderPro.Modules.Inventory.Application.Inventory.Queries.GetServiceCapabilities;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.AdjustStock;
using OrderPro.Modules.Inventory.Application.Transfers;
using OrderPro.Modules.Inventory.Presentation.Stocks;
using OrderPro.Modules.Inventory.Presentation.Transfers;

namespace OrderPro.Modules.Inventory.ContractTests;

public sealed class ApiContractTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void UnifiedEnvelopeUsesCamelCaseContract()
    {
        var data = new ServiceCapabilityResponse(
            "Inventory",
            ["sample"],
            "InventoryDatabase",
            "eventual");

        string json = JsonSerializer.Serialize(data, SerializerOptions);

        Assert.Contains("\"service\":\"Inventory\"", json, StringComparison.Ordinal);
        Assert.Contains("\"dataOwnership\":\"InventoryDatabase\"", json, StringComparison.Ordinal);
        Assert.Contains("\"capabilities\":", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ReservationContractExposesReplayState()
    {
        var dto = new StockReservationResponse(Guid.NewGuid(), 2.5m, DateTime.UtcNow.AddMinutes(30), true);
        string json = JsonSerializer.Serialize(dto, SerializerOptions);
        Assert.Contains("\"isReplay\":true", json, StringComparison.Ordinal);
        Assert.Contains("\"quantity\":2.5", json, StringComparison.Ordinal);
    }

    [Fact]
    public void AdministrativeStockOperationIsTenantFreeAndConcurrencyAware()
    {
        var request = new StockOperationRequest
        {
            ProductId = Guid.NewGuid(),
            WarehouseId = Guid.NewGuid(),
            Quantity = 2,
            IdempotencyKey = "device:1",
            CorrelationId = Guid.NewGuid(),
            RowVersion = "row-version"
        };
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"rowVersion\":\"row-version\"", json, StringComparison.Ordinal);

        string[] properties = typeof(AdjustStockCommand).GetProperties().Select(x => x.Name).ToArray();
        Assert.Contains(nameof(AdjustStockCommand.RowVersion), properties);
        Assert.DoesNotContain("TenantId", properties);
    }

    [Fact]
    public void InventoryDocumentContractsNeverAcceptTenantOrActor()
    {
        var request = new CreateStockTransfer.Request
        {
            TransferNumber = "TR-1",
            SourceWarehouseId = Guid.NewGuid(),
            DestinationWarehouseId = Guid.NewGuid(),
            Lines = [new StockTransferLineRequest(Guid.NewGuid(), null, 2)],
            IdempotencyKey = "device:operation"
        };
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("createdBy", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"idempotencyKey\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("ActorUserId", typeof(CreateStockTransfer.Request).GetProperties().Select(x => x.Name));
    }
}
