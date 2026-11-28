using OrderPro.Modules.Pricing.Domain.Vendors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Pricing.Infrastructure.Vendors.Configurations;

internal sealed class VendorConfiguration : IEntityTypeConfiguration<Vendor>
{
    public void Configure(EntityTypeBuilder<Vendor> builder)
    {
        builder.ToTable("Vendors");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.Address).HasMaxLength(4000);
        builder.Property(x => x.EconomicCode).HasMaxLength(50);
        builder.Property(x => x.ImagePath).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.Navigation(x => x.Branches).HasField("_branches");

        builder.HasMany(x => x.Branches)
            .WithOne(x => x.Vendor)
            .HasForeignKey(x => x.VendorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(VendorSeedData.All);
    }
}
