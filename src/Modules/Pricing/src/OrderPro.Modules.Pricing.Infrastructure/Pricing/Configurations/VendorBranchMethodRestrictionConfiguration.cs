using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorBranches.VendorBranchMethodRestrictions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Pricing.Infrastructure.Pricing.Configurations;

internal sealed class VendorBranchMethodRestrictionConfiguration : IEntityTypeConfiguration<VendorBranchMethodRestriction>
{
    public void Configure(EntityTypeBuilder<VendorBranchMethodRestriction> builder)
    {
        builder.ToTable("VendorBranchMethodRestrictions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);

        builder.HasOne(x => x.VendorBranch)
            .WithMany(x => x.MethodRestrictions)
            .HasForeignKey(x => x.VendorBranchId)
            .OnDelete(DeleteBehavior.ClientCascade);
    }
}
