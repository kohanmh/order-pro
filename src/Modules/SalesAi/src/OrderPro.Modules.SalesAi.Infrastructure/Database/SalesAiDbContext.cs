using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.Database;

public sealed class SalesAiDbContext(DbContextOptions<SalesAiDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<SalesPolicy> Policies { get; set; }
    internal DbSet<SalesOpportunity> Opportunities { get; set; }
    internal DbSet<PersonalizedOffer> Offers { get; set; }
    internal DbSet<PersonalizedOfferEvent> OfferEvents { get; set; }
    internal DbSet<DailySalesBriefing> Briefings { get; set; }
    internal DbSet<VisitSlot> Visits { get; set; }
    internal DbSet<SalesDecision> Decisions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.SalesAi);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesAiDbContext).Assembly);
    }
}

internal sealed class SalesPolicyConfiguration : IEntityTypeConfiguration<SalesPolicy>
{
    public void Configure(EntityTypeBuilder<SalesPolicy> builder)
    {
        builder.ToTable("Policies");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.RuleJson).HasMaxLength(4000).IsRequired();
    }
}

internal sealed class SalesOpportunityConfiguration : IEntityTypeConfiguration<SalesOpportunity>
{
    public void Configure(EntityTypeBuilder<SalesOpportunity> builder)
    {
        builder.ToTable("Opportunities");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Title).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Score).HasPrecision(18, 4);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
    }
}

internal sealed class PersonalizedOfferConfiguration : IEntityTypeConfiguration<PersonalizedOffer>
{
    public void Configure(EntityTypeBuilder<PersonalizedOffer> builder)
    {
        builder.ToTable("Offers");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Amount).HasPrecision(18, 3);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.ApprovalStatus).HasConversion<string>().HasMaxLength(24);
    }
}

internal sealed class PersonalizedOfferEventConfiguration : IEntityTypeConfiguration<PersonalizedOfferEvent>
{
    public void Configure(EntityTypeBuilder<PersonalizedOfferEvent> builder)
    {
        builder.ToTable("OfferEvents");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Kind).HasConversion<string>().HasMaxLength(24);
        builder.HasIndex(item => item.OfferId);
    }
}

internal sealed class DailySalesBriefingConfiguration : IEntityTypeConfiguration<DailySalesBriefing>
{
    public void Configure(EntityTypeBuilder<DailySalesBriefing> builder)
    {
        builder.ToTable("Briefings");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Body).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.IsPublished).IsRequired();
        builder.HasIndex(item => new { item.VisitorUserId, item.BriefingDate }).IsUnique();
    }
}

internal sealed class VisitSlotConfiguration : IEntityTypeConfiguration<VisitSlot>
{
    public void Configure(EntityTypeBuilder<VisitSlot> builder)
    {
        builder.ToTable("VisitSlots");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.DraftLinesJson).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.OutreachJson).HasMaxLength(4000).IsRequired();
        builder.HasIndex(item => new { item.VisitorUserId, item.StartsAtUtc });
    }
}

internal sealed class SalesDecisionConfiguration : IEntityTypeConfiguration<SalesDecision>
{
    public void Configure(EntityTypeBuilder<SalesDecision> builder)
    {
        builder.ToTable("DecisionLogs");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Kind).HasConversion<string>().HasMaxLength(24);
        builder.Property(item => item.Outcome).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Reason).HasMaxLength(400).IsRequired();
        builder.HasIndex(item => item.OccurredAtUtc);
    }
}
