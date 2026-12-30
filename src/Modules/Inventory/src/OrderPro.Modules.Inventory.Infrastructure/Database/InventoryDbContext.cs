using System.Data;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Infrastructure.Database;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Warehouse> Warehouses { get; set; }
    internal DbSet<Stock> Stocks { get; set; }
    internal DbSet<StockReservation> StockReservations { get; set; }
    internal DbSet<StockReservationLotAllocation> StockReservationLotAllocations { get; set; }
    internal DbSet<StockMovement> StockMovements { get; set; }
    internal DbSet<InventoryLot> InventoryLots { get; set; }
    internal DbSet<PurchaseReceipt> PurchaseReceipts { get; set; }
    internal DbSet<PurchaseReceiptLine> PurchaseReceiptLines { get; set; }
    internal DbSet<StockTransfer> StockTransfers { get; set; }
    internal DbSet<StockTransferLine> StockTransferLines { get; set; }
    internal DbSet<CycleCount> CycleCounts { get; set; }
    internal DbSet<CycleCountLine> CycleCountLines { get; set; }
    internal DbSet<InventoryOperation> InventoryOperations { get; set; }
    internal DbSet<RouteReturnReceipt> RouteReturnReceipts { get; set; }
    internal DbSet<DistributorOrderTransfer> DistributorOrderTransfers { get; set; }
    internal DbSet<DistributorOrderReservation> DistributorOrderReservations { get; set; }
    internal DbSet<DistributorStockSyncState> DistributorStockSyncStates { get; set; }
    internal DbSet<DistributorStockSyncBatch> DistributorStockSyncBatches { get; set; }
    internal DbSet<DistributorTransferEvent> DistributorTransferEvents { get; set; }
    internal DbSet<DistributorDispatchBatch> DistributorDispatchBatches { get; set; }
    internal DbSet<DistributorDispatchBatchItem> DistributorDispatchBatchItems { get; set; }

    public async Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(concurrencyError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    public Task<Result<T>> ExecuteSerializableAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(action, concurrencyError, conflictError, cancellationToken);

    public async Task<Result> ExecuteSerializableAsync(
        Func<CancellationToken, Task<Result>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        Result<bool> result = await ExecuteAsync(
            async ct =>
            {
                Result inner = await action(ct);
                return inner.IsFailure ? Result.Failure<bool>(inner.Error) : Result.Success(true);
            },
            concurrencyError,
            conflictError,
            cancellationToken);

        return result.IsFailure ? Result.Failure(result.Error) : Result.Success();
    }

    private async Task<Result<T>> ExecuteAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken)
    {
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try
        {
            Result<T> result = await action(cancellationToken);
            if (result.IsFailure)
            {
                ChangeTracker.Clear();
                return result;
            }

            await SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            ChangeTracker.Clear();
            return Result.Failure<T>(concurrencyError);
        }
        catch (DbUpdateException exception) when (FindSqlException(exception) is Microsoft.Data.SqlClient.SqlException sql)
        {
            ChangeTracker.Clear();
            return Result.Failure<T>(MapSqlException(sql, concurrencyError, conflictError));
        }
        catch (DbUpdateException)
        {
            ChangeTracker.Clear();
            return Result.Failure<T>(conflictError);
        }
        catch (InvalidOperationException exception) when (FindSqlException(exception) is Microsoft.Data.SqlClient.SqlException sql)
        {
            ChangeTracker.Clear();
            return Result.Failure<T>(MapSqlException(sql, concurrencyError, conflictError));
        }
        catch (Microsoft.Data.SqlClient.SqlException exception)
        {
            ChangeTracker.Clear();
            return Result.Failure<T>(MapSqlException(exception, concurrencyError, conflictError));
        }
    }

    private static Error MapSqlException(
        Microsoft.Data.SqlClient.SqlException exception,
        Error concurrencyError,
        Error conflictError) =>
        exception.Number switch
        {
            1205 => Error.Conflict("Inventory.ConcurrencyConflict", "تضاد همزمانی موجودی."),
            2601 or 2627 => conflictError,
            -2 => Error.Conflict("Inventory.CommitUnknown", "نتیجه ثبت موجودی در حال بررسی است."),
            51005 => StockErrors.ReservationBusy,
            51008 => StockErrors.InsufficientStock,
            _ => concurrencyError
        };

    private static Microsoft.Data.SqlClient.SqlException? FindSqlException(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is Microsoft.Data.SqlClient.SqlException sql)
            {
                return sql;
            }
        }

        return null;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAppendOnlyRecords();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnsureAppendOnlyRecords();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Inventory);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);

        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConsumerConfiguration());

        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConsumerConfiguration());
    }

    private void EnsureAppendOnlyRecords()
    {
        if (ChangeTracker.Entries<StockMovement>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<InventoryOperation>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<RouteReturnReceipt>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Inventory ledger, operation and route-return records are append-only.");
        }
    }
}
