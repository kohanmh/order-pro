using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class StoreMethodRestrictionConfiguration : IEntityTypeConfiguration<StoreMethodRestriction>
{
    public void Configure(EntityTypeBuilder<StoreMethodRestriction> builder)
    {
        builder.ToTable("StoreMethodRestrictions");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Scope).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
    }
}
