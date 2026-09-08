using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class StoreCategoryMembershipConfiguration : IEntityTypeConfiguration<StoreCategoryMembership>
{
    public void Configure(EntityTypeBuilder<StoreCategoryMembership> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StoreId).IsRequired();
        builder.Property(x => x.CategoryId).IsRequired();
    }
}