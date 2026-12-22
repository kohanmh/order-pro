using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Shared persistence operations for repositories used by commands.</summary>
public abstract class GenericCommandRepository<TEntity, TId, TDbContext>(CommandRepositoryContext<TDbContext> session)
    : IGenericCommandRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : notnull
    where TDbContext : DbContext
{
    private readonly TDbContext context = session.Context;

    protected bool HasCurrentTransaction => context.Database.CurrentTransaction is not null;

    protected bool IsTracked<TRelated>(TRelated entity) where TRelated : class =>
        context.Entry(entity).State != EntityState.Detached;

    protected void SetOriginalValue<TRelated, TValue>(
        TRelated entity, Expression<Func<TRelated, TValue>> property, TValue value) where TRelated : class =>
        context.Entry(entity).Property(property).OriginalValue = value;

    /// <summary>Loads a tracked entity for a command that needs to change it.</summary>
    public virtual Task<TEntity?> GetByIdAsync(TId id, CancellationToken cancellationToken = default) =>
        context.Set<TEntity>().FindAsync([id], cancellationToken).AsTask();

    public Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default) =>
        context.Set<TEntity>().AnyAsync(predicate, cancellationToken);

    public void Add(TEntity entity) => context.Set<TEntity>().Add(entity);

    public void Delete(TEntity entity) => context.Set<TEntity>().Remove(entity);

    protected Task<int> CountAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct) =>
        context.Set<TEntity>().CountAsync(predicate, ct);

    protected Task<List<TEntity>> LoadAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).ToListAsync(ct);

    protected Task<TEntity?> LoadWithAsync<TNavigation>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TNavigation>> navigation, CancellationToken ct) =>
        context.Set<TEntity>().Include(navigation).FirstOrDefaultAsync(predicate, ct);

    protected Task<List<TEntity>> LoadWithAsync<TNavigation, TOrder>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TNavigation>> navigation,
        Expression<Func<TEntity, TOrder>> orderBy, int take, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).Include(navigation).OrderBy(orderBy).Take(take).ToListAsync(ct);

    protected Task<List<TResult>> ProjectAsync<TResult>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TResult>> projection, CancellationToken ct) =>
        context.Set<TEntity>().AsNoTracking().Where(predicate).Select(projection).ToListAsync(ct);

    protected Task<TResult?> FirstProjectedAsync<TResult, TOrder>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TOrder>> orderBy,
        Expression<Func<TEntity, TResult?>> projection, CancellationToken ct) where TResult : struct =>
        context.Set<TEntity>().Where(predicate).OrderBy(orderBy).Select(projection).FirstOrDefaultAsync(ct);

    protected Task<bool> ExistsRelatedAsync<TRelated>(Expression<Func<TRelated, bool>> predicate, CancellationToken ct)
        where TRelated : class => context.Set<TRelated>().AnyAsync(predicate, ct);

    protected Task<TRelated?> SingleRelatedAsync<TRelated>(Expression<Func<TRelated, bool>> predicate, CancellationToken ct)
        where TRelated : class => context.Set<TRelated>().SingleOrDefaultAsync(predicate, ct);

    protected Task<TRelated?> FirstRelatedAsync<TRelated>(
        Expression<Func<TRelated, bool>> predicate, CancellationToken ct, bool tracked = true)
        where TRelated : class => RelatedQuery<TRelated>(tracked).FirstOrDefaultAsync(predicate, ct);

    protected Task<List<TRelated>> LoadRelatedAsync<TRelated>(
        Expression<Func<TRelated, bool>> predicate, CancellationToken ct, bool tracked = true)
        where TRelated : class => RelatedQuery<TRelated>(tracked).Where(predicate).ToListAsync(ct);

    protected Task<List<TResult>> ProjectRelatedAsync<TRelated, TResult>(
        Expression<Func<TRelated, bool>> predicate, Expression<Func<TRelated, TResult>> projection, CancellationToken ct)
        where TRelated : class => context.Set<TRelated>().AsNoTracking().Where(predicate).Select(projection).ToListAsync(ct);

    protected void AddRelated<TRelated>(TRelated entity) where TRelated : class => context.Set<TRelated>().Add(entity);

    protected void RemoveRelated<TRelated>(TRelated entity) where TRelated : class => context.Set<TRelated>().Remove(entity);

    protected void RemoveRelatedRange<TRelated>(IEnumerable<TRelated> entities) where TRelated : class =>
        context.Set<TRelated>().RemoveRange(entities);

    private IQueryable<TRelated> RelatedQuery<TRelated>(bool tracked) where TRelated : class =>
        tracked ? context.Set<TRelated>() : context.Set<TRelated>().AsNoTracking();
}
