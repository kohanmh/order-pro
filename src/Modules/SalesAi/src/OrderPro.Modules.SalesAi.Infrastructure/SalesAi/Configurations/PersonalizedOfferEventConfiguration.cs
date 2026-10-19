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
        builder.Property(item => item.Kind).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.SnapshotJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.RequestId).HasMaxLength(64).IsRequired();
        builder.HasIndex(item => item.OfferId);
    }
}
