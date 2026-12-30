using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Domain.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Customers.Infrastructure.Stores.Configurations;

internal sealed class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> builder)
    {
        builder.ToTable("Stores");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Fax).HasMaxLength(50);
        builder.Property(x => x.Address).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.PostalCode).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Latitude).HasColumnType("decimal(18,10)");
        builder.Property(x => x.Longitude).HasColumnType("decimal(18,10)");
        builder.Property(x => x.TagCode).HasMaxLength(100).IsRequired();
        builder.Property(x => x.NfcTagGuid).HasMaxLength(64).IsRequired(false);
        builder.Property(x => x.VisitQrCode).HasMaxLength(64).IsRequired(false);
        builder.Property(x => x.Description).HasColumnType("nvarchar(max)").IsRequired(false);
        builder.Property(x => x.RoleCode).HasMaxLength(50);
        builder.Property(x => x.DiscountPercent).HasColumnType("decimal(5,2)").IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RegistrationFingerprint).HasMaxLength(IdempotencyFingerprintCapacity.MaxLength);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.Navigation(x => x.CategoryMemberships).HasField("_categoryMemberships");
        builder.Navigation(x => x.VendorBranches).HasField("_vendorBranches");
        builder.Navigation(x => x.AccessGrants).HasField("_accessGrants");

        builder.HasOne(x => x.Customer)
            .WithMany(x => x.Stores)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.City)
            .WithMany(x => x.Stores)
            .HasForeignKey(x => x.CityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.CategoryMemberships)
            .WithOne(x => x.Store)
            .HasForeignKey(x => x.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.VendorBranches)
            .WithOne(x => x.Store)
            .HasForeignKey(x => x.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.AccessGrants)
            .WithOne(x => x.Store)
            .HasForeignKey(x => x.StoreId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
