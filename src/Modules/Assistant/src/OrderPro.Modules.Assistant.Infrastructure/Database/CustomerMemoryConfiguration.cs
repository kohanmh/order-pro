using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Database;

internal sealed class CustomerMemoryConfiguration : IEntityTypeConfiguration<CustomerMemory>
{
    public void Configure(EntityTypeBuilder<CustomerMemory> builder)
    {
        builder.ToTable("CustomerMemories");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.Content).HasMaxLength(500).IsRequired();
        builder.Property(item => item.ValueHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(item => new { item.CustomerId, item.StoreId, item.Category, item.ValueHash }).IsUnique();
        builder.HasIndex(item => new { item.CustomerId, item.StoreId, item.Status });
    }
}
