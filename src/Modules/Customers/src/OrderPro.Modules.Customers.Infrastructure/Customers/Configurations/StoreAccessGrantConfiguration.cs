using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class StoreAccessGrantConfiguration : IEntityTypeConfiguration<StoreAccessGrant>
{
    public void Configure(EntityTypeBuilder<StoreAccessGrant> builder)
    {
        builder.ToTable("StoreAccessGrants");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.StoreId).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.UserId, x.StoreId }).IsUnique();

        builder.HasOne(x => x.Customer)
            .WithMany(x => x.StoreAccessGrants)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Store)
            .WithMany(x => x.AccessGrants)
            .HasForeignKey(x => x.StoreId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
