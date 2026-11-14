using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorBranches.Configurations;

internal sealed class VendorBranchConfiguration : IEntityTypeConfiguration<VendorBranch>
{
    public void Configure(EntityTypeBuilder<VendorBranch> builder)
    {
        builder.ToTable("VendorBranches");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.Address).HasMaxLength(4000);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => new { x.VendorId, x.Code }).IsUnique();
        builder.HasIndex(x => x.IsActive);

        builder.Navigation(x => x.MethodRestrictions).HasField("_methodRestrictions");
        builder.Navigation(x => x.VendorProducts).HasField("_vendorProducts");

        builder.HasOne(x => x.Vendor)
            .WithMany(x => x.Branches)
            .HasForeignKey(x => x.VendorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.MethodRestrictions)
            .WithOne(x => x.VendorBranch)
            .HasForeignKey(x => x.VendorBranchId)
            .OnDelete(DeleteBehavior.ClientCascade);

        builder.HasMany(x => x.VendorProducts)
            .WithOne(x => x.VendorBranch)
            .HasForeignKey(x => x.VendorBranchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
