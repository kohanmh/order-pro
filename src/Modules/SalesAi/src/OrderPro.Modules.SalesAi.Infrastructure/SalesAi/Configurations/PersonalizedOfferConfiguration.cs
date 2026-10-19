using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.SalesAi.Configurations;

internal sealed class PersonalizedOfferConfiguration : IEntityTypeConfiguration<PersonalizedOffer>
{
    public void Configure(EntityTypeBuilder<PersonalizedOffer> builder)
    {
        builder.ToTable("Offers");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.OfferKind).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.TermsJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.Amount).HasPrecision(15, 2);
        builder.Property(item => item.ListPrice).HasPrecision(15, 2);
        builder.Property(item => item.DiscountPercent).HasPrecision(5, 2);
        builder.Property(item => item.Pitch).HasMaxLength(400).IsRequired();
        builder.Property(item => item.Reason).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.ApprovalStatus).HasConversion<string>().HasMaxLength(24);
        builder.HasIndex(item => new { item.CustomerId, item.StoreId, item.Status });
        builder.HasIndex(item => new { item.ApprovalStatus, item.OfferKind });
    }
}
