using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Infrastructure.ImportRecords;

internal sealed class ImportRecordConfiguration : IEntityTypeConfiguration<ImportRecord>
{
    public void Configure(EntityTypeBuilder<ImportRecord> builder)
    {
        builder.ToTable("ImportRecords");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.SourceCode).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ExternalId).HasMaxLength(200).IsRequired();
        builder.Property(x => x.SourceVersion).HasMaxLength(200);
        builder.Property(x => x.Payload).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(ImportRecord.MaxLastErrorLength);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => new { x.BatchId, x.ExternalId }).IsUnique();
    }
}
