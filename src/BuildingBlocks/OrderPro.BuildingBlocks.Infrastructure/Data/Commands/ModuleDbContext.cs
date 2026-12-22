using Microsoft.EntityFrameworkCore;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options)
{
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
