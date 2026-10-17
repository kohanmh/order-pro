using Microsoft.EntityFrameworkCore;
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
