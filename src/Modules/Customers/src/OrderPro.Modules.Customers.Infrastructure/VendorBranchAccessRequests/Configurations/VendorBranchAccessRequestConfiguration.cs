using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Infrastructure.VendorBranchAccessRequests.Configurations;

internal sealed class VendorBranchAccessRequestConfiguration : IEntityTypeConfiguration<VendorBranchAccessRequest>
{
    public void Configure(EntityTypeBuilder<VendorBranchAccessRequest> builder)
    {
        builder.ToTable("VendorBranchAccessRequests");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.RequestedByUserId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.StoreId).IsRequired();
        builder.Property(x => x.VendorId).IsRequired();
        builder.Property(x => x.VendorBranchId).IsRequired();
        builder.Property(x => x.RequestedFromProductId);
        builder.Property(x => x.RequestedFromVendorProductId);

        builder.Property(x => x.Status).HasConversion<int>().IsRequired();
        builder.Property(x => x.Tag).HasMaxLength(1000);
        builder.Property(x => x.RequestedAtUtc).IsRequired();
        builder.Property(x => x.ReviewedByUserId);
        builder.Property(x => x.ReviewedAtUtc);
        builder.Property(x => x.ReviewNote).HasMaxLength(500);
        builder.Property(x => x.ApprovedStoreVendorBranchId);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => new { x.StoreId, x.VendorBranchId }).IsUnique().HasFilter("[Status] = 0");
        builder.HasIndex(x => new { x.RequestedByUserId, x.RequestedAtUtc });
    }
}
