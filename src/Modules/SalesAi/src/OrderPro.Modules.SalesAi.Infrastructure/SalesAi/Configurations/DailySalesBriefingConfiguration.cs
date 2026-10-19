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
        builder.Property(item => item.Title).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Notes).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.Body).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.RevenueTarget).HasPrecision(15, 2);
        builder.Property(item => item.MaxDiscountPercent).HasPrecision(5, 2);
        builder.Property(item => item.PushBrandsJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.PushProductIdsJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.MandatoryProductIdsJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.PromoOfWeek).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.PriorityCustomerIdsJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.PriorityStoreIdsJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.IsPublished).IsRequired();
        builder.HasIndex(item => new { item.VisitorUserId, item.BriefingDate }).IsUnique();
    }
}
