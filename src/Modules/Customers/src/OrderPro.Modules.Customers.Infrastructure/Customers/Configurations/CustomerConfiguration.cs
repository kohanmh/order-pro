using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(250);
        builder.Property(x => x.FirstName).HasMaxLength(150);
        builder.Property(x => x.LastName).HasMaxLength(150);
        builder.Property(x => x.NationalCode).HasMaxLength(20);
        builder.Property(x => x.EconomicCode).HasMaxLength(50);
        builder.Property(x => x.RegistrationNumber).HasMaxLength(100);
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.PostalCode).HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.CreditLimit).HasPrecision(15, 2);
        builder.Property(x => x.CurrentCredit).HasPrecision(15, 2);
        builder.HasIndex(x => new { x.IsActive, x.Name });
    }
}