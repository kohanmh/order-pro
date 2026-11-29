using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.BuildingBlocks.Infrastructure.Inbox;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("InboxMessages");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Content).HasColumnType("nvarchar(max)");
        builder.Property(o => o.AttemptCount).HasDefaultValue(0).IsRequired();
        builder.Property(o => o.LastAttemptAtUtc).IsRequired(false);
        builder.Property(o => o.NextAttemptAtUtc).IsRequired(false);
        builder.Property(o => o.DeadLetteredAtUtc).IsRequired(false);
    }
}
