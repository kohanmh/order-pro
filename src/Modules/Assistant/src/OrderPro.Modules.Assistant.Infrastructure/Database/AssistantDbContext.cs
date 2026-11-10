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
    internal DbSet<CheckoutPreview> CheckoutPreviews { get; set; }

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
        builder.Property(item => item.Title).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Summary).HasMaxLength(8000);
        builder.HasIndex(item => new { item.UserId, item.CustomerId, item.StoreId, item.Status });
        builder.HasIndex(item => new { item.UserId, item.CustomerId, item.StoreId })
            .IsUnique()
            .HasFilter("[Status] = 'Open'");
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
        builder.Property(item => item.ToolCallId).HasMaxLength(128);
        builder.Property(item => item.ToolName).HasMaxLength(128);
        builder.Property(item => item.ToolArgumentsJson).HasMaxLength(8000);
        builder.Property(item => item.ToolResultJson).HasMaxLength(8000);
        builder.HasIndex(item => item.ConversationId);
        builder.HasIndex(item => new { item.TurnId, item.ToolCallId })
            .IsUnique()
            .HasFilter("[ToolCallId] IS NOT NULL");
    }
}

internal sealed class AgentTurnConfiguration : IEntityTypeConfiguration<AgentTurn>
{
    public void Configure(EntityTypeBuilder<AgentTurn> builder)
    {
        builder.ToTable("AgentTurns");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.BusinessAction).HasMaxLength(16).IsRequired();
        builder.Property(item => item.RequestId).HasMaxLength(64).IsRequired();
        builder.Property(item => item.RequestFingerprint).HasMaxLength(64).IsRequired();
        builder.Property(item => item.UserText).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.AssistantText).HasMaxLength(8000);
        builder.Property(item => item.ErrorCode).HasMaxLength(64);
        builder.Property(item => item.ErrorMessage).HasMaxLength(2000);
        builder.Property(item => item.ProviderTrace).HasMaxLength(2000);
        builder.HasIndex(item => new { item.ConversationId, item.RequestId }).IsUnique();
        builder.HasIndex(item => new { item.Status, item.CreatedAtUtc });
    }
}

internal sealed class CustomerMemoryConfiguration : IEntityTypeConfiguration<CustomerMemory>
{
    public void Configure(EntityTypeBuilder<CustomerMemory> builder)
    {
        builder.ToTable("CustomerMemories");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.Content).HasMaxLength(500).IsRequired();
        builder.Property(item => item.ValueHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(item => new { item.CustomerId, item.StoreId, item.Category, item.ValueHash }).IsUnique();
        builder.HasIndex(item => new { item.CustomerId, item.StoreId, item.Status });
    }
}

internal sealed class CheckoutPreviewConfiguration : IEntityTypeConfiguration<CheckoutPreview>
{
    public void Configure(EntityTypeBuilder<CheckoutPreview> builder)
    {
        builder.ToTable("CheckoutPreviews");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.CartFingerprint).HasMaxLength(64).IsRequired();
        builder.Property(item => item.Token).HasMaxLength(64).IsRequired();
        builder.Property(item => item.PayloadJson).HasMaxLength(8000).IsRequired();
        builder.HasIndex(item => item.Token).IsUnique();
        builder.HasIndex(item => item.CartId);
    }
}
