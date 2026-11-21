using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Finance.Domain.CreditNotes;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

internal sealed class CreditNoteLineConfiguration : IEntityTypeConfiguration<CreditNoteLine>
{
    public void Configure(EntityTypeBuilder<CreditNoteLine> builder)
    {
        builder.ToTable("CreditNoteLines");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.NetMinorUnits);
        builder.Property(x => x.TaxPercent).HasPrecision(5, 2);
    }
}
