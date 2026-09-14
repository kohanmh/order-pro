using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Infrastructure.Database;

public sealed class PricingDbContext(DbContextOptions<PricingDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Vendor> Vendors { get; set; }
    internal DbSet<VendorBranch> VendorBranches { get; set; }
    internal DbSet<VendorBranchMethodRestriction> VendorBranchMethodRestrictions { get; set; }
    internal DbSet<VendorProduct> VendorProducts { get; set; }
    internal DbSet<VendorPrice> VendorPrices { get; set; }
    internal DbSet<PricingMutationReceipt> MutationReceipts { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Pricing);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PricingDbContext).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConfiguration).Assembly);
    }
}
