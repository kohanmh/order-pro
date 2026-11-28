using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Infrastructure.Database;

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
