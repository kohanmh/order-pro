using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Banners.Configurations;

internal sealed class BannerCustomerConfiguration : IEntityTypeConfiguration<BannerCustomer>
{
    public void Configure(EntityTypeBuilder<BannerCustomer> builder)
    {
        builder.ToTable("BannerCustomers");
        builder.HasKey(x => x.Id);
    }
}
