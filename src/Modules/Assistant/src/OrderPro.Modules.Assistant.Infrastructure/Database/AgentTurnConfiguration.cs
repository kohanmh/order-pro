using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Database;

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
