using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class StoreMethodRestrictionConfiguration : IEntityTypeConfiguration<StoreMethodRestriction>
{
    public void Configure(EntityTypeBuilder<StoreMethodRestriction> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Scope).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(x => new { x.Scope, x.ScopeId, x.Kind, x.MethodId }).IsUnique();
    }
}
