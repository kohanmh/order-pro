using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Infrastructure.Database;

public sealed class AssistantDbContext(DbContextOptions<AssistantDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Conversation> Conversations { get; set; }
    internal DbSet<ConversationMessage> Messages { get; set; }
    internal DbSet<AgentTurn> Turns { get; set; }
    internal DbSet<CustomerMemory> Memories { get; set; }
    internal DbSet<CheckoutPreview> CheckoutPreviews { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Assistant);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AssistantDbContext).Assembly);
    }
}
