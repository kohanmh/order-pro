using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Proofs.Configurations;

internal sealed class ProofOfDeliveryDeletionJobConfiguration : IEntityTypeConfiguration<ProofOfDeliveryDeletionJob>
{
    public void Configure(EntityTypeBuilder<ProofOfDeliveryDeletionJob> builder)
    {
        builder.ToTable("ProofOfDeliveryDeletionJobs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StoredName).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.ProofKind).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.StoredName).IsUnique().HasFilter("[StoredName] <> ''");
        builder.HasIndex(x => new { x.CompletedAtUtc, x.ProcessingStartedAtUtc, x.CreatedAtUtc });
    }
}
