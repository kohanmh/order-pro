using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using System.Data;
using System.Data.Common;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Infrastructure.PublicApi;

[ModulePublicApi(typeof(IDistributorStockReservationApi))]
internal sealed class DistributorStockReservationApi(
    OrderPro.Modules.Inventory.Application.Abstractions.Data.IDistributorReservationLookup lookup) : IDistributorStockReservationApi
{
    public async Task<Result> ReserveAsync(
        IModuleWriteTransaction transaction,
        ReserveDistributorStockRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (transaction is not ModuleWriteTransaction)
        {
            return Result.Failure(StockErrors.ReservationConflict);
        }

        var lines = request.Groups
            .SelectMany(group => group.Lines.Select(line => new
            {
                vendorOrderId = group.VendorOrderId,
                vendorId = group.VendorId,
                vendorBranchId = group.VendorBranchId,
                orderLineId = line.OrderLineId,
                productId = line.ProductId,
                vendorProductId = line.VendorProductId,
                quantity = line.Quantity,
                isGift = line.IsGift
            }))
            .ToArray();

        return await ExecuteAsync(
            transaction,
            "usp_ReserveDistributorOrderStock",
            new Dictionary<string, object?>
            {
                ["@OrderId"] = request.OrderId,
                ["@CustomerId"] = request.CustomerId,
                ["@StoreId"] = request.StoreId,
                ["@LinesJson"] = JsonSerializer.Serialize(lines),
                ["@OccurredAtUtc"] = DateTime.UtcNow,
            },
            cancellationToken);
    }

    public Task<Result> CancelBeforeDispatchAsync(
        IModuleWriteTransaction transaction,
        CancelDistributorStockRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        return ExecuteAsync(
            transaction,
            "usp_CancelDistributorOrderReservation",
            new Dictionary<string, object?>
            {
                ["@OrderId"] = request.OrderId,
                ["@VendorOrderId"] = request.VendorOrderId,
                ["@ReasonCode"] = request.ReasonCode,
                ["@IdempotencyKey"] = request.IdempotencyKey,
                ["@OccurredAtUtc"] = DateTime.UtcNow,
            },
            cancellationToken);
    }

    public Task<Result> MarkReadyToSendAsync(
        IModuleWriteTransaction transaction,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        return ExecuteAsync(
            transaction,
            "usp_MarkDistributorOrdersReadyToSend",
            new Dictionary<string, object?>
            {
                ["@OrderId"] = orderId,
                ["@OccurredAtUtc"] = DateTime.UtcNow,
            },
            cancellationToken);
    }

    public Task<bool> HasDistributorReservationAsync(Guid orderId, CancellationToken cancellationToken) =>
        lookup.ExistsForOrderAsync(orderId, cancellationToken);

    private static async Task<Result> ExecuteAsync(
        IModuleWriteTransaction transaction,
        string procedure,
        IReadOnlyDictionary<string, object?> parameters,
        CancellationToken cancellationToken)
    {
        if (transaction is not ModuleWriteTransaction capability)
        {
            return Result.Failure(StockErrors.ReservationConflict);
        }

        try
        {
            await capability.ExecuteProcedureAsync("ordering", "inventory", procedure, parameters, cancellationToken);
            return Result.Success();
        }
        catch (SqlException exception)
        {
            return Result.Failure(Map(exception));
        }
    }

    internal static Error Map(SqlException exception) =>
        exception.Number switch
        {
            51005 => StockErrors.ReservationBusy,
            51006 => StockErrors.InvalidWarehouse,
            51007 => StockErrors.StockNotFound,
            51008 => StockErrors.InsufficientStock,
            51009 => StockErrors.ReservationConflict,
            51010 => StockErrors.ReservationConflict,
            51012 => StockErrors.InvalidSnapshot,
            51013 => StockErrors.DuplicateSnapshotConflict,
            51014 => StockErrors.StaleSnapshot,
            51016 => Error.Conflict(
                "Orders.DistributorConfirmationRequired",
                "سفارش وارد فرایند ارسال به شرکت پخش شده است و لغو آن نیاز به تعیین وضعیت شرکت پخش دارد."),
            1205 => Error.Conflict("Inventory.ConcurrencyConflict", "تضاد همزمانی موجودی."),
            _ => StockErrors.InvalidOperation
        };
}
