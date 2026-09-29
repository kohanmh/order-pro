using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Database;

public sealed class MarketingIntelDbContext(DbContextOptions<MarketingIntelDbContext> options)
    : DbContext(options), IUnitOfWork
{
    internal DbSet<CustomerEvent> CustomerEvents { get; set; }
    internal DbSet<ConsentRecord> ConsentRecords { get; set; }
    internal DbSet<KillSwitch> KillSwitches { get; set; }
    internal DbSet<BlacklistEntry> BlacklistEntries { get; set; }
    internal DbSet<SegmentDefinition> Segments { get; set; }
    internal DbSet<SegmentMembership> SegmentMemberships { get; set; }
    internal DbSet<IntelCampaign> Campaigns { get; set; }
    internal DbSet<CampaignAssignment> CampaignAssignments { get; set; }
    internal DbSet<JourneyDefinition> Journeys { get; set; }
    internal DbSet<ExperimentDefinition> Experiments { get; set; }
    internal DbSet<CustomerScore> CustomerScores { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.MarketingIntel);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MarketingIntelDbContext).Assembly);
    }
}
