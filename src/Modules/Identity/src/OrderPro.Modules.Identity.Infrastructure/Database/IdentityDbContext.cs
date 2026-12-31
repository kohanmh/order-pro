using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Infrastructure.Otps;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace OrderPro.Modules.Identity.Infrastructure.Database;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : ModuleDbContext(options), IOtpAtomicOperations
{

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Identity);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);
        modelBuilder.ConfigureModuleMessaging(Schemas.Identity, useCoveringInboxClaimIndex: true);


    }

    Task<int> IOtpAtomicOperations.InvalidateAsync(string mobile, OtpPurpose purpose, CancellationToken cancellationToken) =>
        Set<OtpCode>().Where(code => code.Mobile == mobile && code.Purpose == purpose && !code.IsUsed)
            .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.IsUsed, true), cancellationToken);

    Task<int> IOtpAtomicOperations.ConsumeAsync(Guid id, string codeHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        Set<OtpCode>().Where(code => code.Id == id && code.CodeHash == codeHash && !code.IsUsed && code.ExpiresAtUtc > nowUtc)
            .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.IsUsed, true), cancellationToken);
}
