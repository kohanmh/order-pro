using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.RuntimeSettings;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;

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

    public async Task<Result> ExecuteRegistrationAsync(
        Func<CancellationToken, Task<Result>> action, CancellationToken cancellationToken)
    {
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);

        try
        {
            Result result = await action(cancellationToken);
            if (result.IsSuccess)
            {
                await SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            ChangeTracker.Clear();
            return Result.Failure(UserErrors.RegistrationPersistenceConflict);
        }
        catch (Microsoft.Data.SqlClient.SqlException exception) when (exception.Number is -2 or 1205 or 1222)
        {
            ChangeTracker.Clear();
            return Result.Failure(UserErrors.RegistrationPersistenceConflict);
        }
        catch (DbUpdateException exception) when (exception.InnerException is Microsoft.Data.SqlClient.SqlException
               { Number: -2 or 1205 or 1222 or 2601 or 2627 })
        {
            ChangeTracker.Clear();
            return Result.Failure(UserErrors.RegistrationPersistenceConflict);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Identity);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);

        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConsumerConfiguration());

        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConsumerConfiguration());
    }
}
