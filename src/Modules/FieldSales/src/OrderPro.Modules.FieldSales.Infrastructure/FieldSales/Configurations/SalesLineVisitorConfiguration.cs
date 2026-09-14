using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales.Configurations;

internal sealed class VisitVerificationPolicyConfiguration : IEntityTypeConfiguration<VisitVerificationPolicy>
{
    public void Configure(EntityTypeBuilder<VisitVerificationPolicy> builder)
    {
        builder.ToTable("VisitVerificationPolicies");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Mode).HasConversion<string>().HasMaxLength(4);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasIndex(x => x.IsDefault).IsUnique().HasFilter("[IsDefault] = 1");
    }
}

internal sealed class SalesLineConfiguration : IEntityTypeConfiguration<SalesLine>
{
    public void Configure(EntityTypeBuilder<SalesLine> builder)
    {
        builder.ToTable("SalesLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.Navigation(x => x.Products).HasField("_products");
        builder.HasMany(x => x.Products)
            .WithOne(x => x.SalesLine)
            .HasForeignKey(x => x.SalesLineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SalesLineProductConfiguration : IEntityTypeConfiguration<SalesLineProduct>
{
    public void Configure(EntityTypeBuilder<SalesLineProduct> builder)
    {
        builder.ToTable("SalesLineProducts");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.SalesLineId, x.ProductId }).IsUnique();
    }
}

internal sealed class VisitorProfileConfiguration : IEntityTypeConfiguration<VisitorProfile>
{
    public void Configure(EntityTypeBuilder<VisitorProfile> builder)
    {
        builder.ToTable("VisitorProfiles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.UserId).IsUnique();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasOne(x => x.Supervisor)
            .WithMany()
            .HasForeignKey(x => x.SupervisorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SalesLine)
            .WithMany()
            .HasForeignKey(x => x.SalesLineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
