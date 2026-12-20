using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Shared persistence operations for repositories used by commands.</summary>
public abstract class GenericCommandRepository<TEntity, TId, TDbContext>(TDbContext context)
    : IGenericCommandRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : notnull
    where TDbContext : DbContext
{
    /// <summary>The entity set owned by this repository.</summary>
    protected DbSet<TEntity> Entities => Set<TEntity>();

    protected DbSet<TRelated> Set<TRelated>() where TRelated : class => context.Set<TRelated>();

    protected bool HasCurrentTransaction => context.Database.CurrentTransaction is not null;

    protected bool IsTracked<TRelated>(TRelated entity) where TRelated : class =>
        context.Entry(entity).State != EntityState.Detached;

    protected void SetOriginalValue<TRelated, TValue>(
        TRelated entity, Expression<Func<TRelated, TValue>> property, TValue value) where TRelated : class =>
        context.Entry(entity).Property(property).OriginalValue = value;

    /// <summary>Loads a tracked entity for a command that needs to change it.</summary>
    public virtual Task<TEntity?> GetByIdAsync(TId id, CancellationToken cancellationToken = default) =>
        Entities.FindAsync([id], cancellationToken).AsTask();

    public Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default) =>
        Entities.AnyAsync(predicate, cancellationToken);

    public void Add(TEntity entity) => Entities.Add(entity);

    public void Delete(TEntity entity) => Entities.Remove(entity);
}
