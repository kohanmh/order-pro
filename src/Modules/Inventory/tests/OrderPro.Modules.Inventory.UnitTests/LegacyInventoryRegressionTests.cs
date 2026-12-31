using FluentValidation.Results;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.RouteReturns.Commands.ApplyRouteReturn;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class LegacyInventoryRegressionTests
{
    [Theory]
    [InlineData(140, false, true)]
    [InlineData(141, false, false)]
    [InlineData(140, true, false)]
    public void Route_return_retains_its_original_raw_key_length(int length, bool padded, bool valid)
    {
        string raw = new('k', length);
        string key = padded ? $" {raw} " : raw;
        var request = new ApplyRouteReturnCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "LOT", 1m, 0m, key);
        ValidationFailure[] errors = new ApplyRouteReturnCommandValidator().Validate(request).Errors
            .Where(error => error.PropertyName == nameof(ApplyRouteReturnCommand.IdempotencyKey)).ToArray();
        if (valid)
        {
            Assert.Empty(errors);
        }
        else
        {
            Assert.Equal("MaximumLengthValidator", Assert.Single(errors).ErrorCode);
        }
    }

    [Fact]
    public void LotExpiryIsInclusiveAndQualityStateAlwaysWins()
    {
        DateTime now = DateTime.UtcNow;
        var today = new DateOnly(2026, 8, 19);
        InventoryLot lot = InventoryFactory.CreateLot(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "LOT-1",
            10,
            today,
            now,
            unitCost: 1,
            supplierReference: "supplier");

        Assert.True(lot.IsSellable(today));
        Assert.False(lot.IsSellable(today.AddDays(1)));
        Assert.True(lot.SetQualityState(InventoryLotStatus.Recalled, "recall", Guid.NewGuid(), now).IsSuccess);
        Assert.False(lot.IsSellable(today));
    }

    [Fact]
    public void CountCanNeverReduceStockBelowReservedQuantity()
    {
        InventoryLot lot = InventoryFactory.CreateLot(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "LOT-2",
            10,
            null,
            DateTime.UtcNow,
            unitCost: 1,
            supplierReference: "supplier");

        Result<decimal> variance = lot.Reconcile(0, DateTime.UtcNow);
        Assert.True(variance.IsSuccess);
        Assert.Equal(-10, variance.Value);
        Assert.Equal(0, lot.Quantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(63)]
    [InlineData(65)]
    public void WorkflowReceiptRejectsMalformedVersionedFingerprint(int length)
    {
        Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> result = InventoryOperations.Resource(
            InventoryOperations.ReceiveTransfer, "key", new VersionedBusinessFingerprint(new string('a', length), new string('A', 64)));

        Assert.True(result.IsFailure);
        Assert.Equal(InventoryDocumentErrors.InvalidFingerprint, result.Error);
    }

    [Fact]
    public void TransferCannotUseTheSameSourceAndDestination()
    {
        var warehouse = Guid.NewGuid();
        Result<StockTransfer> result = StockTransfer.Create(
            "TR-1",
            warehouse,
            warehouse,
            Guid.NewGuid(),
            DateTime.UtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(InventoryDocumentErrors.WarehousesMustDiffer, result.Error);
    }

    [Fact]
    public void FefoSplitsAcrossLotsAndConsumesNullExpiryLast()
    {
        var product = Guid.NewGuid();
        var warehouse = Guid.NewGuid();
        var today = new DateOnly(2026, 8, 19);
        DateTime now = DateTime.UtcNow;
        InventoryLot noExpiry = InventoryFactory.CreateLot(product, warehouse, "NO-EXPIRY", 10, null, now.AddDays(-10));
        InventoryLot later = InventoryFactory.CreateLot(product, warehouse, "LATER", 4, today.AddDays(10), now, unitCost: 1);
        InventoryLot earlier = InventoryFactory.CreateLot(product, warehouse, "EARLIER", 3, today.AddDays(2), now, unitCost: 1);

        IReadOnlyList<FefoLotAllocation> plan = InventoryFactory.Value(
            FefoAllocationPolicy.Plan([noExpiry, later, earlier], product, warehouse, 8, today));

        Assert.Equal([earlier.Id, later.Id, noExpiry.Id], plan.Select(x => x.Lot.Id));
        Assert.Equal([3m, 4m, 1m], plan.Select(x => x.Quantity));
    }

    [Fact]
    public void FefoExcludesExpiredQuarantinedAndOtherTenantLots()
    {
        var product = Guid.NewGuid();
        var warehouse = Guid.NewGuid();
        var today = new DateOnly(2026, 8, 19);
        DateTime now = DateTime.UtcNow;
        InventoryLot valid = InventoryFactory.CreateLot(product, warehouse, "VALID", 2, today, now, unitCost: 1);
        InventoryLot expired = InventoryFactory.CreateLot(product, warehouse, "EXPIRED", 10, today.AddDays(-1), now, unitCost: 1);
        InventoryLot quarantined = InventoryFactory.CreateLot(product, warehouse, "HOLD", 10, today.AddDays(1), now, unitCost: 1);
        Assert.True(quarantined.SetQualityState(InventoryLotStatus.Quarantine, "hold", Guid.NewGuid(), now).IsSuccess);
        InventoryLot outOfScope = InventoryFactory.CreateLot(product, Guid.NewGuid(), "FOREIGN", 10, today.AddDays(1), now, unitCost: 1);

        IReadOnlyList<FefoLotAllocation> plan = InventoryFactory.Value(
            FefoAllocationPolicy.Plan([expired, quarantined, outOfScope, valid], product, warehouse, 2, today));
        Assert.Single(plan);
        Assert.Equal(valid.Id, plan[0].Lot.Id);

        Result<IReadOnlyList<FefoLotAllocation>> missing = FefoAllocationPolicy.Plan(
            [expired, quarantined, outOfScope],
            product,
            warehouse,
            1,
            today);
        Assert.True(missing.IsFailure);
        Assert.Equal(InventoryLotErrors.InsufficientSellable, missing.Error);
    }

    [Fact]
    public void LotAllocationTransitionsMirrorAggregateReservationLifecycle()
    {
        DateTime now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        InventoryLot lot = InventoryFactory.CreateLot(Guid.NewGuid(), Guid.NewGuid(), "LOT", 10, null, now, unitCost: 1);
        Assert.True(lot.Reserve(4, today, now).IsSuccess);
        StockReservationLotAllocation allocation = InventoryFactory.Value(
            StockReservationLotAllocation.Create(Guid.NewGuid(), lot.Id, 4));
        Assert.True(lot.Commit(4, now).IsSuccess);
        Assert.True(allocation.Commit().IsSuccess);
        Assert.Equal(6, lot.Quantity);
        Assert.Equal(0, lot.ReservedQuantity);

        Assert.True(lot.ReverseCommit(4, now).IsSuccess);
        Assert.True(allocation.Reverse().IsSuccess);
        Assert.Equal(10, lot.Quantity);
        Assert.Equal("reversed", allocation.Status);

        Assert.True(lot.Reserve(3, today, now).IsSuccess);
        StockReservationLotAllocation released = InventoryFactory.Value(
            StockReservationLotAllocation.Create(Guid.NewGuid(), lot.Id, 3));
        Assert.True(lot.Release(3, now).IsSuccess);
        Assert.True(released.Release(true).IsSuccess);
        Assert.Equal(0, lot.ReservedQuantity);
        Assert.Equal("expired", released.Status);
    }
}
