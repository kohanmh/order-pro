using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class CustomerCreditLedgerConfiguration : IEntityTypeConfiguration<CustomerCreditLedger>
{
    public void Configure(EntityTypeBuilder<CustomerCreditLedger> builder)
    {
        builder.ToTable("CustomerCreditLedgers");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.ChangeType).HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.Amount).HasPrecision(15, 2);
        builder.Property(x => x.BalanceBefore).HasPrecision(15, 2);
        builder.Property(x => x.BalanceAfter).HasPrecision(15, 2);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(IdempotencyKey.MaxLength);
        builder.HasIndex(x => x.IdempotencyKey).IsUnique().HasFilter("[IdempotencyKey] <> N''");

        builder.HasOne(x => x.Customer)
            .WithMany(x => x.CreditLedgers)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
