using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Settings;
using OrderPro.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.Modules.Identity.Domain.Permissions;

namespace OrderPro.Modules.Identity.Infrastructure.Database;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<User> Users { get; set; }
    internal DbSet<RuntimeSetting> RuntimeSettings { get; set; }
    internal DbSet<UserProductCategory> UserProductCategories { get; set; }
    internal DbSet<Device> Devices { get; set; }
    internal DbSet<DeviceAccessControl> DeviceAccessControls { get; set; }
    internal DbSet<DevicePushToken> DevicePushTokens { get; set; }
    internal DbSet<Session> Sessions { get; set; }
    internal DbSet<OtpCode> OtpCodes { get; set; }
    internal DbSet<OtpSend> OtpSends { get; set; }
    internal DbSet<OtpVerifyAttempt> OtpVerifyAttempts { get; set; }
    internal DbSet<PushSubscription> PushSubscriptions { get; set; }
    internal DbSet<Role> Roles { get; set; }
    internal DbSet<Permission> Permissions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Identity);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConfiguration).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConsumerConfiguration).Assembly);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InboxMessageConfiguration).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InboxMessageConsumerConfiguration).Assembly);
    }
}
