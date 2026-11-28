using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Catalog.Infrastructure.Homepage.Configurations;

internal sealed class HomepageAudienceRestrictionConfiguration : IEntityTypeConfiguration<HomepageAudienceRestriction>
{
    public void Configure(EntityTypeBuilder<HomepageAudienceRestriction> builder)
    {
        builder.ToTable("HomepageAudienceRestrictions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);

        builder.HasOne(x => x.Section)
            .WithMany(x => x.AudienceRestrictions)
            .HasForeignKey(x => x.SectionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
