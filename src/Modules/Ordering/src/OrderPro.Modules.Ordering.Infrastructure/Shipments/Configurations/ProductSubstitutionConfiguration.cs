using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments.Configurations;

internal sealed class ProductSubstitutionConfiguration : IEntityTypeConfiguration<ProductSubstitution>
{
    public void Configure(EntityTypeBuilder<ProductSubstitution> builder)
    {
        builder.ToTable("ProductSubstitutions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Reason).HasMaxLength(1000).IsRequired();

        builder.HasOne(x => x.OrderLine)
            .WithMany()
            .HasForeignKey(x => x.OrderLineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
