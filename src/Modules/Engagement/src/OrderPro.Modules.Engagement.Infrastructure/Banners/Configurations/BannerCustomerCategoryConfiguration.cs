using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomerCategories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Banners.Configurations;

internal sealed class BannerCustomerCategoryConfiguration : IEntityTypeConfiguration<BannerCustomerCategory>
{
    public void Configure(EntityTypeBuilder<BannerCustomerCategory> builder)
    {
        builder.ToTable("BannerCustomerCategories");
        builder.HasKey(x => x.Id);
    }
}
