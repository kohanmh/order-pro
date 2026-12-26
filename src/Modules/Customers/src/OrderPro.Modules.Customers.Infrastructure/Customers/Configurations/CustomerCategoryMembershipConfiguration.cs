using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class CustomerCategoryMembershipConfiguration : IEntityTypeConfiguration<CustomerCategoryMembership>
{
    public void Configure(EntityTypeBuilder<CustomerCategoryMembership> builder)
    {
        builder.ToTable("CustomerCategoryMemberships");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.CategoryId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();

        builder.HasOne(x => x.Customer)
            .WithMany(x => x.CategoryMemberships)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Category)
            .WithMany(x => x.Memberships)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
