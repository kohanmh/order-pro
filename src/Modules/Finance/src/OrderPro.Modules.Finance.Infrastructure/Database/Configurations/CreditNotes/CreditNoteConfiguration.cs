using OrderPro.Modules.Finance.Domain.CreditNotes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

internal sealed class CreditNoteConfiguration : IEntityTypeConfiguration<CreditNote>
{
    public void Configure(EntityTypeBuilder<CreditNote> builder)
    {
        builder.ToTable("CreditNotes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(OrderPro.BuildingBlocks.Domain.IdempotencyKey.MaxLength).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.VoidReason).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsRowVersion();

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
