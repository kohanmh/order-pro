using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class StoreVendorBranchConfiguration : IEntityTypeConfiguration<StoreVendorBranch>
{
    public void Configure(EntityTypeBuilder<StoreVendorBranch> builder)
    {
        builder.ToTable("StoreVendorBranches");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.StoreId).IsRequired();
        builder.Property(x => x.VendorId).IsRequired();
        builder.Property(x => x.VendorBranchId).IsRequired();
        builder.HasIndex(x => x.StoreId);
        builder.HasIndex(x => new { x.StoreId, x.VendorId }).IsUnique();

        builder.HasOne(x => x.Store)
            .WithMany(x => x.VendorBranches)
            .HasForeignKey(x => x.StoreId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
