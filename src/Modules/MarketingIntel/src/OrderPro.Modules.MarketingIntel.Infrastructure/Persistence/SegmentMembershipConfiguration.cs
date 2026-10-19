using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class SegmentMembershipConfiguration : IEntityTypeConfiguration<SegmentMembership>
{
    public void Configure(EntityTypeBuilder<SegmentMembership> builder)
    {
        builder.ToTable("SegmentMemberships");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Reason).HasMaxLength(255).IsRequired();
        builder.HasIndex(item => new { item.SegmentId, item.UserId }).IsUnique();
    }
}
