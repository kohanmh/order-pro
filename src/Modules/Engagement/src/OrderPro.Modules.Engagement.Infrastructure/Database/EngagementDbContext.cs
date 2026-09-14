using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.Campaigns;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Promotions;

namespace OrderPro.Modules.Engagement.Infrastructure.Database;

public sealed class EngagementDbContext(DbContextOptions<EngagementDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Discount> Discounts { get; set; }
    internal DbSet<DiscountTier> DiscountTiers { get; set; }
    internal DbSet<DiscountReservation> DiscountReservations { get; set; }
    internal DbSet<DiscountReservationEntry> DiscountReservationEntries { get; set; }
    internal DbSet<DiscountUsage> DiscountUsages { get; set; }
    internal DbSet<OrderItemDiscount> OrderItemDiscounts { get; set; }
    internal DbSet<Promotion> Promotions { get; set; }
    internal DbSet<PromotionReservation> PromotionReservations { get; set; }
    internal DbSet<Banner> Banners { get; set; }
    internal DbSet<PushCampaign> PushCampaigns { get; set; }
    internal DbSet<PushCampaignRecipient> PushCampaignRecipients { get; set; }
    internal DbSet<CampaignMutationReceipt> CampaignMutationReceipts { get; set; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureImmutableLedgers();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnsureImmutableLedgers();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Engagement);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EngagementDbContext).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConfiguration).Assembly);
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
