using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

namespace OrderPro.Modules.Assistant.Infrastructure.Database;

internal sealed class CheckoutPreviewConfiguration : IEntityTypeConfiguration<CheckoutPreview>
{
    public void Configure(EntityTypeBuilder<CheckoutPreview> builder)
    {
        builder.ToTable("CheckoutPreviews");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.CartFingerprint).HasMaxLength(64).IsRequired();
        builder.Property(item => item.Token).HasMaxLength(64).IsRequired();
        builder.Property(item => item.PayloadJson).HasMaxLength(8000).IsRequired();
        builder.HasIndex(item => item.Token).IsUnique();
        builder.HasIndex(item => item.CartId);
    }
}
