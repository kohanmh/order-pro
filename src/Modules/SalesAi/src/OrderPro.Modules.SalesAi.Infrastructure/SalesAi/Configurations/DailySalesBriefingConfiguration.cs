using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.SalesAi.Configurations;

internal sealed class DailySalesBriefingConfiguration : IEntityTypeConfiguration<DailySalesBriefing>
{
    public void Configure(EntityTypeBuilder<DailySalesBriefing> builder)
    {
        builder.ToTable("Briefings");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Body).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.IsPublished).IsRequired();
        builder.HasIndex(item => new { item.VisitorUserId, item.BriefingDate }).IsUnique();
    }
}
