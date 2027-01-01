using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Infrastructure.Database;

public sealed class AssistantDbContext(DbContextOptions<AssistantDbContext> options) : ModuleDbContext(options)
{

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Assistant);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AssistantDbContext).Assembly);
        modelBuilder.ConfigureModuleMessaging(Schemas.Assistant, useCoveringInboxClaimIndex: true);
    }
}
