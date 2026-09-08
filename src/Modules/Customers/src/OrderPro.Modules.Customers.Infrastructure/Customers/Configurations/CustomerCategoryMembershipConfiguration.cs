using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class CustomerCategoryMembershipConfiguration : IEntityTypeConfiguration<CustomerCategoryMembership>
{
    public void Configure(EntityTypeBuilder<CustomerCategoryMembership> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CategoryId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
    }
}