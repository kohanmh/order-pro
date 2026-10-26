using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Ignore(c => c.RemainingCredit);
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(300);
        builder.Property(x => x.FirstName).HasMaxLength(150);
        builder.Property(x => x.LastName).HasMaxLength(150);
        builder.Property(x => x.NationalCode).HasMaxLength(20);
        builder.Property(x => x.EconomicCode).HasMaxLength(50);
        builder.Property(x => x.RegistrationNumber).HasMaxLength(100);
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.PostalCode).HasMaxLength(20);
        builder.Property(x => x.DeleteReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.CreditLimit).HasPrecision(15, 2);
        builder.Property(x => x.CurrentCredit).HasPrecision(15, 2);
        
        builder.Property(x=>x.OutSourceID).IsRequired().HasMaxLength(100);
        builder.Property(x=>x.OutSourceStatusID).IsRequired().HasMaxLength(100);
        builder.Property(x=>x.OutSourceCompanyID).IsRequired(false);

        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => new { x.IsActive, x.Name });

        builder.Navigation(x => x.Stores).HasField("_stores");
        builder.Navigation(x => x.CategoryMemberships).HasField("_categoryMemberships");
        builder.Navigation(x => x.Memberships).HasField("_memberships");
        builder.Navigation(x => x.CreditLedgers).HasField("_creditLedgers");
        builder.Navigation(x => x.StoreAccessGrants).HasField("_storeAccessGrants");

        builder.HasMany(x => x.Stores)
            .WithOne(x => x.Customer)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.CategoryMemberships)
            .WithOne(x => x.Customer)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Memberships)
            .WithOne(x => x.Customer)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.CreditLedgers)
            .WithOne(x => x.Customer)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.StoreAccessGrants)
            .WithOne(x => x.Customer)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
