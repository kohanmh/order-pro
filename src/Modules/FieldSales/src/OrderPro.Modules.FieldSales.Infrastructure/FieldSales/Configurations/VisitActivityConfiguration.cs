using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales.Configurations;

internal sealed class VisitActivityConfiguration : IEntityTypeConfiguration<VisitActivity>
{
    public void Configure(EntityTypeBuilder<VisitActivity> builder)
    {
        builder.ToTable("VisitActivities");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Action).HasMaxLength(40).IsRequired();
        builder.Property(x => x.MetadataJson).HasMaxLength(4000).IsRequired();
        builder.HasIndex(x => new { x.VisitId, x.OccurredAtUtc, x.Id });
        builder.HasIndex(x => new { x.ActorUserId, x.OccurredAtUtc });
    }
}
