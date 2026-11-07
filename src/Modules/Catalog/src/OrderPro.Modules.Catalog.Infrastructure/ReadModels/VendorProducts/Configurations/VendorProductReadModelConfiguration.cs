using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Catalog.Domain.ReadModels.VendorProducts;

namespace OrderPro.Modules.Catalog.Infrastructure.ReadModels.VendorProducts.Configurations;

internal sealed class VendorProductReadModelConfiguration: IEntityTypeConfiguration<VendorProductReadModel>
{
    public void Configure(EntityTypeBuilder<VendorProductReadModel> builder)
    {
        builder.ToTable(
            "VendorProductReadModels",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_VendorProducts_MinimumQuantity","[MinimumQuantity] IS NULL OR [MinimumQuantity] >= 1");
                tableBuilder.HasCheckConstraint("CK_VendorProducts_SourceVersion","[SourceVersion] >= 0");
            });

        builder.HasKey(x => x.VendorProductId);

        builder.Property(x => x.VendorProductId).ValueGeneratedNever();

        builder.Property(x => x.VendorId).IsRequired();

        builder.Property(x => x.VendorBranchId).IsRequired();

        builder.Property(x => x.ProductId).IsRequired();

        builder.Property(x => x.VendorSku).HasMaxLength(100).IsRequired();

        builder.Property(x => x.MinimumQuantity);

        builder.Property(x => x.IsActive).IsRequired();

        builder.Property(x => x.SourceVersion).HasColumnType("bigint").IsRequired();

        builder.Property(x => x.SourceUpdatedAtUtc).HasPrecision(7).IsRequired();

        builder.Property(x => x.ProjectedAtUtc).HasPrecision(7).IsRequired();


        builder.HasIndex(x => new{x.VendorBranchId,x.ProductId}).IsUnique();

        builder.HasIndex(x => new{x.VendorId,x.IsActive,x.ProductId});

        builder.HasIndex(x => new{x.ProductId,x.IsActive});

        builder.HasIndex(x => new{x.VendorBranchId,x.IsActive,x.ProductId});
    }
}