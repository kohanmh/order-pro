using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomerCategories;
using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomers;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCatalogCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomerCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomers;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountProducts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountStoreCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountVendors;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;
using OrderPro.Modules.Engagement.Domain.PromotionReservations;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.PushCampaignRecipients;
using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;

namespace OrderPro.Modules.Engagement.Infrastructure.Database;

public sealed class EngagementDbContext(DbContextOptions<EngagementDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Discount> Discounts { get; set; }
    internal DbSet<DiscountTier> DiscountTiers { get; set; }
    internal DbSet<DiscountTierGiftOption> DiscountTierGiftOptions { get; set; }
    internal DbSet<DiscountTierGiftOptionItem> DiscountTierGiftOptionItems { get; set; }
    internal DbSet<DiscountTierProduct> DiscountTierProducts { get; set; }
    internal DbSet<DiscountProduct> DiscountProducts { get; set; }
    internal DbSet<DiscountCatalogCategory> DiscountCatalogCategories { get; set; }
    internal DbSet<DiscountCustomer> DiscountCustomers { get; set; }
    internal DbSet<DiscountCustomerCategory> DiscountCustomerCategories { get; set; }
    internal DbSet<DiscountStoreCategory> DiscountStoreCategories { get; set; }
    internal DbSet<DiscountVendor> DiscountVendors { get; set; }
    internal DbSet<DiscountReservation> DiscountReservations { get; set; }
    internal DbSet<DiscountReservationEntry> DiscountReservationEntries { get; set; }
    internal DbSet<DiscountUsage> DiscountUsages { get; set; }
    internal DbSet<OrderItemDiscount> OrderItemDiscounts { get; set; }
    internal DbSet<Promotion> Promotions { get; set; }
    internal DbSet<PromotionReservation> PromotionReservations { get; set; }
    internal DbSet<Banner> Banners { get; set; }
    internal DbSet<BannerCustomer> BannerCustomers { get; set; }
    internal DbSet<BannerCustomerCategory> BannerCustomerCategories { get; set; }
    internal DbSet<PushCampaign> PushCampaigns { get; set; }
    internal DbSet<PushCampaignRecipient> PushCampaignRecipients { get; set; }
    internal DbSet<CampaignMutationReceipt> CampaignMutationReceipts { get; set; }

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
        catch (Exception exception) when (IsDeadlock(exception))
        {
            return Result.Failure(concurrencyError);
        }
        catch (DbUpdateException exception) when (conflictError == DiscountErrors.CodeAlreadyExists
            && exception.InnerException is SqlException { Number: 207 or 208 })
        {
            return Result.Failure(DiscountErrors.StorageSchemaOutOfDate);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    public async Task<bool> TryLockDiscountReservationsAsync(CancellationToken cancellationToken = default)
    {
        DiscountResourceLockResult result = await TryLockDiscountResourcesAsync(
            ["engagement-discount-reserve"],
            4000,
            cancellationToken);
        return result.Granted;
    }

    public async Task<DiscountResourceLockResult> TryLockDiscountResourcesAsync(
        IReadOnlyList<string> resources,
        int timeoutMilliseconds,
        CancellationToken cancellationToken = default)
    {
        if (resources.Count == 0)
        {
            return new DiscountResourceLockResult(true, 0, "GrantedImmediately", null, 0);
        }

        if (!Database.IsRelational() || Database.CurrentTransaction is null)
        {
            return new DiscountResourceLockResult(true, 0, "GrantedImmediately", null, 0);
        }

        DbConnection connection = Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        long waited = 0;
        int lastCode = 0;
        string? lastType = null;
        foreach (string resourceName in resources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int code = await AcquireAppLockAsync(
                connection,
                resourceName,
                timeoutMilliseconds,
                cancellationToken);
            watch.Stop();
            waited += watch.ElapsedMilliseconds;
            lastCode = code;
            lastType = ResourceType(resourceName);
            if (code < 0)
            {
                return new DiscountResourceLockResult(
                    false,
                    code,
                    InterpretLock(code),
                    lastType,
                    waited);
            }
        }

        return new DiscountResourceLockResult(
            true,
            lastCode,
            InterpretLock(lastCode),
            lastType,
            waited);
    }

    private async Task<int> AcquireAppLockAsync(
        DbConnection connection,
        string resourceName,
        int timeoutMilliseconds,
        CancellationToken cancellationToken)
    {
        await using DbCommand command = connection.CreateCommand();
        command.Transaction = Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText =
            """
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = @resource,
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = @timeout;
            SELECT @result;
            """;

        DbParameter resource = command.CreateParameter();
        resource.ParameterName = "@resource";
        resource.Value = resourceName;
        command.Parameters.Add(resource);

        DbParameter timeout = command.CreateParameter();
        timeout.ParameterName = "@timeout";
        timeout.Value = timeoutMilliseconds;
        command.Parameters.Add(timeout);

        object? code = await command.ExecuteScalarAsync(cancellationToken);
        return code is int result ? result : -999;
    }

    private static string ResourceType(string resource)
    {
        if (resource.StartsWith("engagement:reservation:", StringComparison.Ordinal))
        {
            return "reservation";
        }

        if (resource.StartsWith("engagement:discount:", StringComparison.Ordinal))
        {
            return "discount";
        }

        return "legacy";
    }

    private static string InterpretLock(int resultCode) =>
        resultCode switch
        {
            0 => "GrantedImmediately",
            1 => "GrantedAfterWait",
            -1 => "Timeout",
            -2 => "Cancelled",
            -3 => "DeadlockVictim",
            _ => "ParameterOrExecutionError"
        };

    public async Task<IEngagementTransaction?> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational())
        {
            return null;
        }

        IDbContextTransaction transaction = await Database.BeginTransactionAsync(cancellationToken);
        return new EngagementTransaction(transaction);
    }

    public async Task<IEngagementTransaction?> BeginSerializableTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational())
        {
            return null;
        }

        IDbContextTransaction transaction =
            await Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        return new EngagementTransaction(transaction);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureImmutableLedgers();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureImmutableLedgers();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Engagement);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EngagementDbContext).Assembly);

        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConsumerConfiguration());

        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConsumerConfiguration());
    }

    private static bool IsDeadlock(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql && sql.Number == 1205)
            {
                return true;
            }
        }

        return false;
    }

    private void EnsureImmutableLedgers()
    {
        if (ChangeTracker.Entries<DiscountUsage>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<OrderItemDiscount>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Discount attribution ledgers are append-only.");
        }
    }
}

internal sealed class EngagementTransaction(IDbContextTransaction transaction) : IEngagementTransaction
{
    public Task CommitAsync(CancellationToken cancellationToken = default) =>
        transaction.CommitAsync(cancellationToken);

    public ValueTask DisposeAsync() => transaction.DisposeAsync();
}
