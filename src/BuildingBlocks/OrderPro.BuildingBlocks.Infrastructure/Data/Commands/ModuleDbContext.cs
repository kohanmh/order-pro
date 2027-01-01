using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options)
{
    /// <summary>Applies the concrete module's own mappings and shared messaging model in their existing order.</summary>
    protected void ConfigureOwnedModuleModel(ModelBuilder modelBuilder, string schema,
        bool useCoveringInboxClaimIndex = true, bool useNonConfirmPendingClaimIndex = false,
        bool useEventKindActiveClaimIndex = false)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        modelBuilder.HasDefaultSchema(schema);
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);
        modelBuilder.ConfigureModuleMessaging(schema, useCoveringInboxClaimIndex,
            useNonConfirmPendingClaimIndex, useEventKindActiveClaimIndex);
    }

    public sealed override int SaveChanges() => throw DirectSaveDenied();

    public sealed override int SaveChanges(bool acceptAllChangesOnSuccess) => throw DirectSaveDenied();

    public sealed override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        throw DirectSaveDenied();

    public sealed override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default) =>
        throw DirectSaveDenied();

    internal Task<int> SaveFromUnitOfWorkAsync(CancellationToken cancellationToken) =>
        base.SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);

    private static InvalidOperationException DirectSaveDenied() =>
        new("Save changes through the owning module's unit of work.");
}
