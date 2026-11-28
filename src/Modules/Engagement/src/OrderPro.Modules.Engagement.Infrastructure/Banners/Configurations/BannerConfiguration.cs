using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Banners.Configurations;

internal sealed class BannerConfiguration : IEntityTypeConfiguration<Banner>
{
    public void Configure(EntityTypeBuilder<Banner> builder)
    {
        builder.ToTable("Banners");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.MediaObjectKey).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.TargetPath).HasMaxLength(500).IsRequired(false);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.IsActive, x.SortOrder });
        MapAudience(builder, x => x.Customers, "_customers");
        MapAudience(builder, x => x.CustomerCategories, "_customerCategories");
    }

    private static void MapAudience<TAudience>(
        EntityTypeBuilder<Banner> builder,
        System.Linq.Expressions.Expression<Func<Banner, IEnumerable<TAudience>?>> navigation,
        string fieldName)
        where TAudience : class
    {
        builder.Navigation(navigation).HasField(fieldName);
        builder.HasMany(navigation)
            .WithOne(nameof(BannerCustomer.Banner))
            .HasForeignKey(nameof(BannerCustomer.BannerId))
            .OnDelete(DeleteBehavior.ClientCascade);
    }
}
