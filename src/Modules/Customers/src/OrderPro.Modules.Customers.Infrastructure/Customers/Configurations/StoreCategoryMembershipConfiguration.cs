using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class StoreCategoryMembershipConfiguration : IEntityTypeConfiguration<StoreCategoryMembership>
{
    public void Configure(EntityTypeBuilder<StoreCategoryMembership> builder)
    {
        builder.ToTable("StoreCategoryMemberships");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.StoreId).IsRequired();
        builder.Property(x => x.CategoryId).IsRequired();

        builder.HasOne(x => x.Store)
            .WithMany(x => x.CategoryMemberships)
            .HasForeignKey(x => x.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Category)
            .WithMany(x => x.Memberships)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
