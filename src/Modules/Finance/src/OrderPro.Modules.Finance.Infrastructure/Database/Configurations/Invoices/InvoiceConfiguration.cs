using OrderPro.Modules.Finance.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Finance.Infrastructure.Invoices.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.OutstandingMinorUnits);
        builder.Ignore(x => x.CanReceivePayment);
        builder.Property(x => x.InvoiceNumber).HasMaxLength(80);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.CustomerNameSnapshot).HasMaxLength(300);
        builder.Property(x => x.StoreNameSnapshot).HasMaxLength(300);
        builder.Property(x => x.VendorNameSnapshot).HasMaxLength(300);
        builder.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.DocumentStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.VoidReason).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Navigation(x => x.Lines).HasField("_lines");
        builder.HasMany(x => x.Lines).WithOne(x => x.Invoice).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}
