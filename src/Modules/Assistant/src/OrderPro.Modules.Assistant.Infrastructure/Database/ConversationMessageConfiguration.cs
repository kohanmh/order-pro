using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Database;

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
