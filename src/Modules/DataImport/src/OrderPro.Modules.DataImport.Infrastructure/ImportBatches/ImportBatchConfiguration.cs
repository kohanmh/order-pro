using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.DataImport.Domain.ImportBatches;

namespace OrderPro.Modules.DataImport.Infrastructure.ImportBatches;

internal sealed class ImportBatchConfiguration : IEntityTypeConfiguration<ImportBatch>
{
    public void Configure(EntityTypeBuilder<ImportBatch> builder)
    {
        builder.ToTable("ImportBatches");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.SourceCode).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.SourceBatchId).HasMaxLength(200);

        builder.HasMany(x => x.Records)
            .WithOne()
            .HasForeignKey(x => x.BatchId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(x => x.Records).HasField("_records");

        builder.HasIndex(x => new { x.SourceCode, x.EntityType, x.SourceBatchId })
            .IsUnique()
            .HasFilter("[SourceBatchId] IS NOT NULL");
    }
}
