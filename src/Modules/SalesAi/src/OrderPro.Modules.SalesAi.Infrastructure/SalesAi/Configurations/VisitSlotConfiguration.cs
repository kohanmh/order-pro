using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.SalesAi.Configurations;

internal sealed class VisitSlotConfiguration : IEntityTypeConfiguration<VisitSlot>
{
    public void Configure(EntityTypeBuilder<VisitSlot> builder)
    {
        builder.ToTable("VisitSlots");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.DraftLinesJson).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.OutreachJson).HasMaxLength(4000).IsRequired();
        builder.HasIndex(item => new { item.VisitorUserId, item.StartsAtUtc });
    }
}
