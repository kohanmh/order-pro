using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class ReturnRequestConfiguration : IEntityTypeConfiguration<ReturnRequest>
{
    public void Configure(EntityTypeBuilder<ReturnRequest> builder)
    {
        builder.ToTable("ReturnRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasMaxLength(32).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.Navigation(x => x.Lines).HasField("_lines");
        builder.HasMany(x => x.Lines)
            .WithOne(x => x.ReturnRequest)
            .HasForeignKey(x => x.ReturnId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
