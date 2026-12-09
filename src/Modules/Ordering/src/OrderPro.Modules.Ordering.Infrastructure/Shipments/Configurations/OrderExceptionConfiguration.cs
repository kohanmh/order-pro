using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments.Configurations;

internal sealed class OrderExceptionConfiguration : IEntityTypeConfiguration<OrderException>
{
    public void Configure(EntityTypeBuilder<OrderException> builder)
    {
        builder.ToTable("OrderExceptions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ExceptionType).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Description).HasMaxLength(1000).IsRequired();

        builder.HasOne(x => x.OrderLine)
            .WithMany()
            .HasForeignKey(x => x.OrderLineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
