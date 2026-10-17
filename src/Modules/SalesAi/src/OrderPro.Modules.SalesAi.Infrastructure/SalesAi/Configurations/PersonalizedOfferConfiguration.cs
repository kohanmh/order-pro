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
        builder.Property(item => item.Amount).HasPrecision(18, 3);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.ApprovalStatus).HasConversion<string>().HasMaxLength(24);
    }
}
