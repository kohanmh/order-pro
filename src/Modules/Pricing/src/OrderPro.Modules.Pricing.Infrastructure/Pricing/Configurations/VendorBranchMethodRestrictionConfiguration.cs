using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Infrastructure.Pricing.Configurations;

internal sealed class VendorBranchMethodRestrictionConfiguration : IEntityTypeConfiguration<VendorBranchMethodRestriction>
{
    public void Configure(EntityTypeBuilder<VendorBranchMethodRestriction> builder)
    {
        builder.ToTable("VendorBranchMethodRestrictions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(x => new { x.VendorBranchId, x.Kind, x.MethodId }).IsUnique();

        builder.HasOne(x => x.VendorBranch)
            .WithMany(x => x.MethodRestrictions)
            .HasForeignKey(x => x.VendorBranchId)
            .OnDelete(DeleteBehavior.ClientCascade);
    }
}
