using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Mutations;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.OutstandingMinorUnits);
        builder.Ignore(x => x.CanReceivePayment);
        builder.HasIndex(x => x.OrderId).IsUnique();
        builder.HasIndex(x => x.InvoiceNumber).IsUnique();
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
        builder.HasMany(x => x.Lines)
            .WithOne(x => x.Invoice)
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("InvoiceLines");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.TotalMinorUnits);
        builder.Ignore(x => x.NetMinorUnits);
        builder.Property(x => x.TaxPercent).HasPrecision(5, 2);
        builder.Property(x => x.PricingSource).HasMaxLength(50);
        builder.Property(x => x.PricingReference).HasMaxLength(160);
        builder.Property(x => x.ProductNameSnapshot).HasMaxLength(300);
        builder.Property(x => x.ProductSkuSnapshot).HasMaxLength(100);
        builder.Property(x => x.UnitSnapshot).HasMaxLength(50);
        builder.Property(x => x.VendorNameSnapshot).HasMaxLength(300);
        builder.HasIndex(x => new { x.InvoiceId, x.Id }).IsUnique();
        builder.HasIndex(x => new { x.InvoiceId, x.SourceOrderItemId }).IsUnique().HasFilter("[SourceOrderItemId] IS NOT NULL");
    }
}

internal sealed class PaymentEntryConfiguration : IEntityTypeConfiguration<PaymentEntry>
{
    public void Configure(EntityTypeBuilder<PaymentEntry> builder)
    {
        builder.ToTable("PaymentLedger");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Method).HasMaxLength(64);
        builder.Property(x => x.Reference).HasMaxLength(200);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64);
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.InvoiceId, x.OccurredAtUtc });
        builder.HasOne(x => x.Invoice)
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CreditNoteConfiguration : IEntityTypeConfiguration<CreditNote>
{
    public void Configure(EntityTypeBuilder<CreditNote> builder)
    {
        builder.ToTable("CreditNotes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.VoidReason).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => x.ReturnRequestId).IsUnique().HasFilter("[ReturnRequestId] IS NOT NULL");
        builder.HasIndex(x => new { x.OriginalInvoiceId, x.Status });
        builder.Navigation(x => x.Lines).HasField("_lines");
        builder.HasOne(x => x.OriginalInvoice)
            .WithMany()
            .HasForeignKey(x => x.OriginalInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines)
            .WithOne(x => x.CreditNote)
            .HasForeignKey(x => x.CreditNoteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CreditNoteLineConfiguration : IEntityTypeConfiguration<CreditNoteLine>
{
    public void Configure(EntityTypeBuilder<CreditNoteLine> builder)
    {
        builder.ToTable("CreditNoteLines");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.NetMinorUnits);
        builder.Property(x => x.TaxPercent).HasPrecision(5, 2);
        builder.HasIndex(x => new { x.CreditNoteId, x.Id }).IsUnique();
    }
}

internal sealed class FinanceMutationReceiptConfiguration : IEntityTypeConfiguration<FinanceMutationReceipt>
{
    public void Configure(EntityTypeBuilder<FinanceMutationReceipt> builder)
    {
        builder.ToTable("FinanceMutationReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).HasMaxLength(64);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160);
        builder.Property(x => x.Fingerprint).HasMaxLength(64);
        builder.HasIndex(x => new { x.Operation, x.IdempotencyKey }).IsUnique();
    }
}
