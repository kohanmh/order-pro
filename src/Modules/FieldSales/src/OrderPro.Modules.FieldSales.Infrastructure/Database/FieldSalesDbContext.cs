using System.Data;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Infrastructure.Database;

public sealed class FieldSalesDbContext(DbContextOptions<FieldSalesDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<SalesRoute> SalesRoutes { get; set; }
    internal DbSet<RouteVisit> RouteVisits { get; set; }
    internal DbSet<VisitActivity> VisitActivities { get; set; }
    internal DbSet<AssistedOrder> AssistedOrders { get; set; }
    internal DbSet<VisitVerificationPolicy> VisitVerificationPolicies { get; set; }
    internal DbSet<SalesLine> SalesLines { get; set; }
    internal DbSet<SalesLineProduct> SalesLineProducts { get; set; }
    internal DbSet<VisitorProfile> VisitorProfiles { get; set; }
    internal DbSet<VisitorLocation> VisitorLocations { get; set; }
    internal DbSet<RouteStore> RouteStores { get; set; }
    internal DbSet<RouteSchedule> RouteSchedules { get; set; }
    internal DbSet<ScheduleException> ScheduleExceptions { get; set; }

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
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.FieldSales);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FieldSalesDbContext).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConfiguration).Assembly);
    }
}
