using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class ModelRegistryConfiguration : IEntityTypeConfiguration<ModelRegistry>
{
    public void Configure(EntityTypeBuilder<ModelRegistry> builder)
    {
        builder.ToTable("ModelRegistries");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(120).IsRequired();
        builder.Property(item => item.Version).HasMaxLength(32).IsRequired();
        builder.Property(item => item.Status).HasMaxLength(32).IsRequired();
        builder.Property(item => item.MetricsJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(item => item.FeatureSchemaJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(item => item.Notes).HasMaxLength(500).IsRequired();
        builder.Property(item => item.RowVersion).IsRowVersion();
        builder.HasIndex(item => new { item.Name, item.Version }).IsUnique();
    }
}
