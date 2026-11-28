using OrderPro.Modules.Pricing.Domain.PricingMutationReceipts;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorBranches.VendorBranchMethodRestrictions;
using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Domain.Vendors;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;

namespace OrderPro.Modules.Pricing.Infrastructure.Database;

public sealed class PricingDbContext(DbContextOptions<PricingDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Vendor> Vendors { get; set; }
    internal DbSet<VendorBranch> VendorBranches { get; set; }
    internal DbSet<VendorBranchMethodRestriction> VendorBranchMethodRestrictions { get; set; }
    internal DbSet<VendorProduct> VendorProducts { get; set; }
    internal DbSet<VendorPrice> VendorPrices { get; set; }
    internal DbSet<VendorPriceHistory> VendorPriceHistories { get; set; }
    internal DbSet<PricingMutationReceipt> MutationReceipts { get; set; }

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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Pricing);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PricingDbContext).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConfiguration).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConsumerConfiguration).Assembly);
    }
}
