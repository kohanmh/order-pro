using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Database;

public sealed class AssistantDbContext(DbContextOptions<AssistantDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Conversation> Conversations { get; set; }
    internal DbSet<ConversationMessage> Messages { get; set; }
    internal DbSet<AgentTurn> Turns { get; set; }
    internal DbSet<CustomerMemory> Memories { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Assistant);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AssistantDbContext).Assembly);
    }
}

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("Conversations");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(item => new { item.UserId, item.Status });
    }
}

internal sealed class ConversationMessageConfiguration : IEntityTypeConfiguration<ConversationMessage>
{
    public void Configure(EntityTypeBuilder<ConversationMessage> builder)
    {
        builder.ToTable("Messages");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Role).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Body).HasMaxLength(8000).IsRequired();
        builder.HasIndex(item => item.ConversationId);
    }
}

internal sealed class AgentTurnConfiguration : IEntityTypeConfiguration<AgentTurn>
{
    public void Configure(EntityTypeBuilder<AgentTurn> builder)
    {
        builder.ToTable("AgentTurns");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.UserText).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.AssistantText).HasMaxLength(8000);
    }
}

internal sealed class CustomerMemoryConfiguration : IEntityTypeConfiguration<CustomerMemory>
{
    public void Configure(EntityTypeBuilder<CustomerMemory> builder)
    {
        builder.ToTable("CustomerMemories");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Content).HasMaxLength(2000).IsRequired();
        builder.HasIndex(item => item.UserId);
    }
}
