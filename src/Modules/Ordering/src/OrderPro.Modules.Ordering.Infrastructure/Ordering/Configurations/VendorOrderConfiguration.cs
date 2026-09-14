using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Domain.VendorOrders;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class VendorOrderConfiguration : IEntityTypeConfiguration<VendorOrder>
{
    public void Configure(EntityTypeBuilder<VendorOrder> builder)
    {
        builder.ToTable("VendorOrders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Notes).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.OrderId, x.VendorBranchId }).IsUnique();
        builder.HasIndex(x => new { x.VendorBranchId, x.Status, x.CreatedAtUtc });
        builder.HasOne(x => x.PaymentMethod)
            .WithMany()
            .HasForeignKey(x => x.PaymentMethodId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.DeliveryMethod)
            .WithMany()
            .HasForeignKey(x => x.DeliveryMethodId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
