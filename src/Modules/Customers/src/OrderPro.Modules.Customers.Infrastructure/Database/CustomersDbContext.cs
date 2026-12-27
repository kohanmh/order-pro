using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Infrastructure.Database;

public sealed class CustomersDbContext(
    DbContextOptions<CustomersDbContext> options,
    ILogger<CustomersDbContext>? logger = null) : DbContext(options), IUnitOfWork
{
    private const int MaxDeadlockAttempts = 3;

    internal DbSet<Customer> Customers { get; set; }
    internal DbSet<CustomerCategory> CustomerCategories { get; set; }
    internal DbSet<CustomerMembership> CustomerMemberships { get; set; }
    internal DbSet<CustomerCategoryMembership> CustomerCategoryMemberships { get; set; }
    internal DbSet<CustomerMutationReceipt> CustomerMutationReceipts { get; set; }
    internal DbSet<CustomerCreditLedger> CustomerCreditLedgers { get; set; }
    internal DbSet<City> Cities { get; set; }
    internal DbSet<Province> Provinces { get; set; }
    internal DbSet<Country> Countries { get; set; }
    internal DbSet<Store> Stores { get; set; }
    internal DbSet<StoreCategory> StoreCategories { get; set; }
    internal DbSet<StoreVendorBranch> StoreVendorBranches { get; set; }
    internal DbSet<StoreCategoryMembership> StoreCategoryMemberships { get; set; }
    internal DbSet<StoreMethodRestriction> StoreMethodRestrictions { get; set; }
    internal DbSet<StoreAccessGrant> StoreAccessGrants { get; set; }
    internal DbSet<VendorBranchAccessRequest> VendorBranchAccessRequest { get; set; }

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

    public void ClearChanges() => ChangeTracker.Clear();

    public async Task<Result> ExecuteRegistrationAsync(
        Func<CancellationToken, Task<Result>> action, Error conflict, CancellationToken cancellationToken)
    {
        for (int attempt = 1; attempt <= MaxDeadlockAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (attempt > 1)
            {
                ClearChanges();
                await Task.Delay(RandomNumberGenerator.GetInt32(20, 81), cancellationToken);
            }

            await using IDbContextTransaction transaction =
                await Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            try
            {
                Result result = await action(cancellationToken);
                if (result.IsFailure)
                {
                    return result;
                }

                await SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return Result.Success();
            }
            catch (DbUpdateConcurrencyException)
            {
                ClearChanges();
                return Result.Failure(conflict);
            }
            catch (Exception exception) when (IsDeadlock(exception))
            {
                ClearChanges();
                logger?.LogWarning(
                    exception,
                    "Customers registration deadlock on attempt {Attempt} of {MaxAttempts}.",
                    attempt,
                    MaxDeadlockAttempts);
                if (attempt == MaxDeadlockAttempts)
                {
                    return Result.Failure(conflict);
                }
            }
            catch (DbUpdateException)
            {
                ClearChanges();
                return Result.Failure(conflict);
            }
            catch (DbException)
            {
                ClearChanges();
                return Result.Failure(conflict);
            }
        }

        return Result.Failure(conflict);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Customers);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomersDbContext).Assembly);

        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConsumerConfiguration());

        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConsumerConfiguration());
    }

    private static bool IsDeadlock(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: 1205 })
            {
                return true;
            }
        }

        return false;
    }
}
