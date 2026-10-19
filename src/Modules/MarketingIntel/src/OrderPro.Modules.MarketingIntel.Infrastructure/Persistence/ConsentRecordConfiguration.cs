using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        builder.ToTable("ConsentRecords");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Destination).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Purpose).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.Channel).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Decision).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Source).HasMaxLength(64).IsRequired();
        builder.Property(item => item.Notes).HasMaxLength(255).IsRequired();
        builder.HasIndex(item => new { item.UserId, item.Purpose, item.Channel })
            .IsUnique()
            .HasFilter("[UserId] IS NOT NULL");
        builder.HasIndex(item => new { item.UserId, item.Channel, item.RecordedAtUtc });
    }
}
