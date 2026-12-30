using System.Data;
using System.Data.Common;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Infrastructure.PublicApi;

internal sealed class DistributorStockReservationApi(
    OrderPro.BuildingBlocks.Application.Data.IDbConnectionFactory dbConnectionFactory) : IDistributorStockReservationApi
{
    public async Task<Result> ReserveAsync(
        DbTransaction transaction,
        ReserveDistributorStockRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (transaction.Connection is null)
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
            "inventory.usp_ReserveDistributorOrderStock",
            command =>
            {
                command.Parameters.Add(new SqlParameter("@OrderId", request.OrderId));
                command.Parameters.Add(new SqlParameter("@CustomerId", request.CustomerId));
                command.Parameters.Add(new SqlParameter("@StoreId", request.StoreId));
                command.Parameters.Add(new SqlParameter("@LinesJson", JsonSerializer.Serialize(lines)));
                command.Parameters.Add(new SqlParameter("@OccurredAtUtc", DateTime.UtcNow));
            },
            cancellationToken);
    }

    public Task<Result> CancelBeforeDispatchAsync(
        DbTransaction transaction,
        CancelDistributorStockRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        return ExecuteAsync(
            transaction,
            "inventory.usp_CancelDistributorOrderReservation",
            command =>
            {
                command.Parameters.Add(new SqlParameter("@OrderId", request.OrderId));
                command.Parameters.Add(new SqlParameter("@VendorOrderId", (object?)request.VendorOrderId ?? DBNull.Value));
                command.Parameters.Add(new SqlParameter("@ReasonCode", request.ReasonCode));
                command.Parameters.Add(new SqlParameter("@IdempotencyKey", request.IdempotencyKey));
                command.Parameters.Add(new SqlParameter("@OccurredAtUtc", DateTime.UtcNow));
            },
            cancellationToken);
    }

    public Task<Result> MarkReadyToSendAsync(
        DbTransaction transaction,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        return ExecuteAsync(
            transaction,
            "inventory.usp_MarkDistributorOrdersReadyToSend",
            command =>
            {
                command.Parameters.Add(new SqlParameter("@OrderId", orderId));
                command.Parameters.Add(new SqlParameter("@OccurredAtUtc", DateTime.UtcNow));
            },
            cancellationToken);
    }

    public async Task<bool> HasDistributorReservationAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int count = await Dapper.SqlMapper.ExecuteScalarAsync<int>(
            connection,
            """
            SELECT COUNT(1)
            FROM inventory.DistributorOrderReservations
            WHERE OrderId = @OrderId
            """,
            new { OrderId = orderId });
        return count > 0;
    }

    private static async Task<Result> ExecuteAsync(
        DbTransaction transaction,
        string procedure,
        Action<SqlCommand> bind,
        CancellationToken cancellationToken)
    {
        if (transaction is not SqlTransaction sqlTransaction || transaction.Connection is not SqlConnection connection)
        {
            return Result.Failure(StockErrors.ReservationConflict);
        }

        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = sqlTransaction;
        command.CommandType = CommandType.StoredProcedure;
#pragma warning disable CA2100
        command.CommandText = procedure;
#pragma warning restore CA2100
        bind(command);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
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
