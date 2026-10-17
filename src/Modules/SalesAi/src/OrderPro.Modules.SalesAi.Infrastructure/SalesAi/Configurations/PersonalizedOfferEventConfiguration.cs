using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.SalesAi.Configurations;

internal sealed class PersonalizedOfferEventConfiguration : IEntityTypeConfiguration<PersonalizedOfferEvent>
{
    public void Configure(EntityTypeBuilder<PersonalizedOfferEvent> builder)
    {
        builder.ToTable("OfferEvents");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Kind).HasConversion<string>().HasMaxLength(24);
        builder.HasIndex(item => item.OfferId);
    }
}
