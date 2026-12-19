using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Shared persistence operations for repositories used by commands.</summary>
public abstract class GenericRepository<TEntity, TId, TDbContext>(TDbContext context)
    : ICommandRepository<TEntity, TId>
    where TEntity : AggregateRoot<TId>
    where TId : notnull
    where TDbContext : DbContext
{
    /// <summary>The module-scoped context for focused repository queries.</summary>
    protected TDbContext Context { get; } = context;

    /// <summary>The aggregate-root set owned by this repository.</summary>
    protected DbSet<TEntity> Entities => Context.Set<TEntity>();

    /// <summary>Loads a tracked aggregate for a command that needs to change it.</summary>
    public virtual Task<TEntity?> GetByIdAsync(TId id, CancellationToken cancellationToken = default) =>
        Entities.FindAsync([id], cancellationToken).AsTask();

    public Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default) =>
        Entities.AnyAsync(predicate, cancellationToken);

    public void Add(TEntity entity) => Entities.Add(entity);

    public void Delete(TEntity entity) => Entities.Remove(entity);
}
