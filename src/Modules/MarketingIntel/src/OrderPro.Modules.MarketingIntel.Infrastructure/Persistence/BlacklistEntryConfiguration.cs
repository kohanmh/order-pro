using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class BlacklistEntryConfiguration : IEntityTypeConfiguration<BlacklistEntry>
{
    public void Configure(EntityTypeBuilder<BlacklistEntry> builder)
    {
        builder.ToTable("BlacklistEntries");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Destination).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Reason).HasMaxLength(300).IsRequired();
        builder.HasIndex(item => new { item.IsActive, item.UserId });
    }
}
