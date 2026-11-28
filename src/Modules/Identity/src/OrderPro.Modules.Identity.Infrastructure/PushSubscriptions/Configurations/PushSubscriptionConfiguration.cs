using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.PushSubscriptions.Configurations;

internal sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("PushSubscriptions");
        builder.HasKey(subscription => subscription.Id);
        builder.Property(subscription => subscription.UserId).IsRequired();
        builder.Property(subscription => subscription.Endpoint).IsRequired().HasMaxLength(500);
        builder.Property(subscription => subscription.P256dh).IsRequired().HasMaxLength(255);
        builder.Property(subscription => subscription.Auth).IsRequired().HasMaxLength(255);
        builder.HasIndex(subscription => subscription.Endpoint)
            .IsUnique()
            .HasDatabaseName("IX_PushSubscriptions_Endpoint");
        builder.HasIndex(subscription => new { subscription.UserId, subscription.IsActive })
            .HasDatabaseName("IX_PushSubscriptions_User_Active");
    }
}
