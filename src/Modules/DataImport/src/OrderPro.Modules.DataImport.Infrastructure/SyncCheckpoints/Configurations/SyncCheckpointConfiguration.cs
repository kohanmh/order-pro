using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

namespace OrderPro.Modules.DataImport.Infrastructure.SyncCheckpoints;

internal sealed class SyncCheckpointConfiguration : IEntityTypeConfiguration<SyncCheckpoint>
{
    public void Configure(EntityTypeBuilder<SyncCheckpoint> builder)
    {
        builder.ToTable("SyncCheckpoints");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.SourceCode).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.PublicationBatchId).HasMaxLength(200).IsRequired();
        builder.Property(x => x.LastProcessedId).HasMaxLength(200);
        builder.Property(x => x.LastProcessedPage).IsRequired();
        builder.Property(x => x.BatchSize).IsRequired();
        builder.Property(x => x.ExtractedRecords).IsRequired();
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => new { x.SourceCode, x.EntityType, x.PublicationBatchId }).IsUnique();
    }
}
