using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.FulfillmentOperations;
using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Domain.ReturnRequests.ReturnLines;
using OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;

namespace OrderPro.Modules.Ordering.Infrastructure.Database;

public sealed class OrderingDbContext(DbContextOptions<OrderingDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Order> Orders { get; set; }
    internal DbSet<OrderLine> OrderLines { get; set; }
    internal DbSet<OrderStatusHistory> OrderStatusHistory { get; set; }
    internal DbSet<FulfillmentOperation> FulfillmentOperations { get; set; }
    internal DbSet<Cart> Carts { get; set; }
    internal DbSet<CartItem> CartItems { get; set; }
    internal DbSet<CartVolumeGiftChoice> CartVolumeGiftChoices { get; set; }
    internal DbSet<OrderVolumeGiftDecision> OrderVolumeGiftDecisions { get; set; }
    internal DbSet<PaymentMethod> PaymentMethods { get; set; }
    internal DbSet<DeliveryMethod> DeliveryMethods { get; set; }
    internal DbSet<VendorOrder> VendorOrders { get; set; }
    internal DbSet<DeliveryAssignment> DeliveryAssignments { get; set; }
    internal DbSet<DeliveryStatusHistory> DeliveryStatusHistory { get; set; }
    internal DbSet<DeliverySlot> DeliverySlots { get; set; }
    internal DbSet<DeliveryRoute> DeliveryRoutes { get; set; }
    internal DbSet<RouteStop> RouteStops { get; set; }
    internal DbSet<RoutingOperation> RoutingOperations { get; set; }
    internal DbSet<Shipment> Shipments { get; set; }
    internal DbSet<ShipmentItem> ShipmentItems { get; set; }
    internal DbSet<ShipmentAllocation> ShipmentAllocations { get; set; }
    internal DbSet<ProductSubstitution> ProductSubstitutions { get; set; }
    internal DbSet<OrderException> OrderExceptions { get; set; }
    internal DbSet<ReturnRequest> ReturnRequests { get; set; }
    internal DbSet<ReturnLine> ReturnLines { get; set; }
    internal DbSet<ReturnItem> ReturnItems { get; set; }
    internal DbSet<ReturnReceipt> ReturnReceipts { get; set; }
    internal DbSet<ReturnReceiptLine> ReturnReceiptLines { get; set; }
    internal DbSet<DriverLiability> DriverLiabilities { get; set; }
    internal DbSet<RouteSettlementLine> RouteSettlementLines { get; set; }
    internal DbSet<ProofOfDeliveryDeletionJob> ProofOfDeliveryDeletionJobs { get; set; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        MarkNewStatusHistoryAsAdded();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        MarkNewStatusHistoryAsAdded();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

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
                return result;
            }

            await SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<T>(concurrencyError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure<T>(conflictError);
        }
        catch (Microsoft.Data.SqlClient.SqlException)
        {
            // Serializable deadlocks / lock timeouts must not become unhandled HTTP 500.
            return Result.Failure<T>(concurrencyError);
        }
    }

    private void MarkNewStatusHistoryAsAdded()
    {
        foreach (EntityEntry<OrderStatusHistory> entry in ChangeTracker.Entries<OrderStatusHistory>())
        {
            if (entry.State == EntityState.Modified)
            {
                entry.State = EntityState.Added;
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Ordering);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderingDbContext).Assembly);

        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConsumerConfiguration());

        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConsumerConfiguration());
    }
}
