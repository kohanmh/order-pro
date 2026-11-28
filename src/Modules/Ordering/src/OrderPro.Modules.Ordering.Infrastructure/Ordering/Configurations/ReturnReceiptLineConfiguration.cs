using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class ReturnReceiptLineConfiguration : IEntityTypeConfiguration<ReturnReceiptLine>
{
    public void Configure(EntityTypeBuilder<ReturnReceiptLine> builder)
    {
        builder.ToTable("ReturnReceiptLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InspectedCondition).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Notes).HasMaxLength(1000).IsRequired();

        builder.HasOne(x => x.ReturnReceipt)
            .WithMany()
            .HasForeignKey(x => x.ReturnReceiptId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ReturnItem)
            .WithMany()
            .HasForeignKey(x => x.ReturnItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
