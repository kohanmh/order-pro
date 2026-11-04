using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.Verification;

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
