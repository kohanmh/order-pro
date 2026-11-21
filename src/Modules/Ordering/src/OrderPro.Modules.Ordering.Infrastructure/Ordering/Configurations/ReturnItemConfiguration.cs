using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Domain.Returns;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class ReturnItemConfiguration : IEntityTypeConfiguration<ReturnItem>
{
    public void Configure(EntityTypeBuilder<ReturnItem> builder)
    {
        builder.ToTable("ReturnItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Condition).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Resolution).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.LotNumber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000).IsRequired();

        builder.HasOne(x => x.ReturnRequest)
            .WithMany()
            .HasForeignKey(x => x.ReturnRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
