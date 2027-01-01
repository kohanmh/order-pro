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
    /// <summary>Reads command validation facts, including locking reads, in the caller's write transaction.</summary>
    protected Task<List<TResult>> ReadCommandValidationRowsAsync<TResult>(FormattableString sql, CancellationToken ct)
    {
        ValidateCommandRead(sql);
        return context.Database.SqlQuery<TResult>(sql).ToListAsync(ct);
    }

    protected Task<TEntity?> LoadLockedEntityAsync(FormattableString sql, CancellationToken ct)
    {
        ValidateCommandRead(sql);
        return context.Set<TEntity>().FromSql(sql).SingleOrDefaultAsync(ct);
    }

    private void ValidateCommandRead(FormattableString sql)
    {
        if (!HasCurrentTransaction)
        {
            throw new InvalidOperationException("Command validation requires an active transaction.");
        }

        object[] parameters = sql.GetArguments().Select((_, index) => (object)$"@p{index}").ToArray();
        Queries.ReadOnlySqlValidator.Validate(string.Format(System.Globalization.CultureInfo.InvariantCulture, sql.Format, parameters),
            context.Model.GetDefaultSchema() ?? throw new InvalidOperationException("Missing module schema."));
    }

    /// <summary>Serializes a check-and-insert on an aggregate whose predicate has no supporting index.</summary>
    protected async Task<bool> TryAcquireAggregateWriteLockAsync(CancellationToken cancellationToken)
    {
        int status = await CommandRepositoryContext<TDbContext>.AcquireLockAsync(
            context, $"OrderPro:command:{typeof(TEntity).FullName}", 5000, cancellationToken);
        return status switch
        {
            0 or 1 => true,
            -1 or -3 => false,
            -2 => throw new OperationCanceledException(cancellationToken),
            _ => throw new InvalidOperationException($"SQL Server could not acquire the aggregate write lock ({status}).")
        };
    }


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

    protected Task<TEntity?> LoadFirstWithAsync(
        Expression<Func<TEntity, bool>> predicate, CancellationToken ct,
        params Expression<Func<TEntity, object?>>[] navigations) =>
        WithNavigations(navigations).FirstOrDefaultAsync(predicate, ct);

    protected Task<TEntity?> LoadSingleWithAsync(
        Expression<Func<TEntity, bool>> predicate, CancellationToken ct,
        params Expression<Func<TEntity, object?>>[] navigations) =>
        WithNavigations(navigations).SingleOrDefaultAsync(predicate, ct);

    protected void DetachRelated<TRelated>(TRelated entity) where TRelated : class =>
        context.Entry(entity).State = EntityState.Detached;

    protected Task<List<TEntity>> LoadManyWithAsync(
        Expression<Func<TEntity, bool>> predicate, CancellationToken ct,
        params Expression<Func<TEntity, object?>>[] navigations) =>
        WithNavigations(navigations).Where(predicate).ToListAsync(ct);

    protected Task<List<TEntity>> LoadOrderedWithAsync<TOrder>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TOrder>> orderBy,
        CancellationToken ct, params Expression<Func<TEntity, object?>>[] navigations) =>
        WithNavigations(navigations).Where(predicate).OrderBy(orderBy).ToListAsync(ct);

    protected Task<List<TEntity>> LoadOrderedAsync<TOrder>(
        Expression<Func<TEntity, TOrder>> orderBy, CancellationToken ct) =>
        context.Set<TEntity>().OrderBy(orderBy).ToListAsync(ct);

    protected Task<List<TEntity>> LoadDescendingAsync<TOrder>(
        Expression<Func<TEntity, TOrder>> orderBy, int take, CancellationToken ct) =>
        context.Set<TEntity>().OrderByDescending(orderBy).Take(take).ToListAsync(ct);

    protected Task<List<TEntity>> LoadDescendingWhereAsync<TOrder, TThen>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TOrder>> orderBy,
        Expression<Func<TEntity, TThen>> thenBy, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).OrderByDescending(orderBy).ThenByDescending(thenBy).ToListAsync(ct);

    protected Task<TEntity?> FirstDescendingWhereAsync<TOrder, TThen>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TOrder>> orderBy,
        Expression<Func<TEntity, TThen>> thenBy, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).OrderByDescending(orderBy).ThenByDescending(thenBy).FirstOrDefaultAsync(ct);

    protected Task<int> CountRelatedAsync<TRelated>(Expression<Func<TRelated, bool>> predicate, CancellationToken ct)
        where TRelated : class => context.Set<TRelated>().CountAsync(predicate, ct);

    protected Task<List<TEntity>> LoadOrderedAsync<TOrder>(
        Expression<Func<TEntity, TOrder>> orderBy, int take, CancellationToken ct) =>
        context.Set<TEntity>().OrderBy(orderBy).Take(take).ToListAsync(ct);

    protected Task<TEntity?> LoadSingleSplitAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct,
        params string[] navigationPaths) =>
        WithSplitNavigations(navigationPaths).SingleOrDefaultAsync(predicate, ct);

    protected Task<List<TEntity>> LoadManySplitAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct,
        params string[] navigationPaths) =>
        WithSplitNavigations(navigationPaths).Where(predicate).ToListAsync(ct);

    protected Task<List<TEntity>> LoadOrderedSplitAsync<TOrder, TThen>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TOrder>> orderByDescending,
        Expression<Func<TEntity, TThen>> thenBy, CancellationToken ct, params string[] navigationPaths) =>
        WithSplitNavigations(navigationPaths).Where(predicate).OrderByDescending(orderByDescending).ThenBy(thenBy).ToListAsync(ct);

    private IQueryable<TEntity> WithSplitNavigations(string[] navigationPaths)
    {
        IQueryable<TEntity> query = context.Set<TEntity>().AsSplitQuery();
        foreach (string path in navigationPaths)
        {
            query = query.Include(path);
        }
        return query;
    }

    private IQueryable<TEntity> WithNavigations(params Expression<Func<TEntity, object?>>[] navigations)
    {
        IQueryable<TEntity> query = context.Set<TEntity>();
        foreach (Expression<Func<TEntity, object?>> navigation in navigations)
        {
            query = query.Include(navigation);
        }

        return query;
    }

    protected Task<List<TEntity>> LoadOrderedWhereAsync<TOrder>(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<TEntity, TOrder>> orderBy, int take, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).OrderBy(orderBy).Take(take).ToListAsync(ct);

    protected Task<TEntity?> FirstOrderedWhereAsync<TOrder>(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<TEntity, TOrder>> orderBy, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).OrderBy(orderBy).FirstOrDefaultAsync(ct);

    protected Task<TEntity?> FirstOrderedWhereAsync<TOrder, TThen>(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<TEntity, TOrder>> orderBy, Expression<Func<TEntity, TThen>> thenBy, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).OrderBy(orderBy).ThenBy(thenBy).FirstOrDefaultAsync(ct);

    protected async Task<decimal> SumWhereAsync(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<TEntity, decimal?>> selector, CancellationToken ct) =>
        await context.Set<TEntity>().Where(predicate).SumAsync(selector, ct) ?? 0;

    protected Task<long> SumInt64WhereAsync(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<TEntity, long>> selector, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).SumAsync(selector, ct);

    protected Task<List<TRelated>> LoadRelatedByKeysAsync<TRelated, TKey>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TKey>> key,
        Expression<Func<TRelated, TKey>> relatedKey, CancellationToken ct) where TRelated : class =>
        context.Set<TRelated>().AsNoTracking().Join(context.Set<TEntity>().Where(predicate), relatedKey, key,
            (related, _) => related).ToListAsync(ct);

    protected Task<bool> ExistsRelatedJoinAsync<TLeft, TRight, TKey>(
        Expression<Func<TRight, bool>> rightPredicate, Expression<Func<TLeft, TKey>> leftKey,
        Expression<Func<TRight, TKey>> rightKey, CancellationToken ct)
        where TLeft : class where TRight : class => context.Set<TLeft>()
            .Join(context.Set<TRight>().Where(rightPredicate), leftKey, rightKey, (left, right) => left)
            .AnyAsync(ct);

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

    // Typed command-side reads on the current write scope. The caller chooses tracking
    // and order explicitly; no unrestricted IQueryable or DbContext is exposed.
    protected Task<List<TRelated>> LoadRelatedOrderedAsync<TRelated, TOrder>(
        Expression<Func<TRelated, bool>> predicate, Expression<Func<TRelated, TOrder>> orderBy,
        bool descending, bool tracked, CancellationToken ct) where TRelated : class
    {
        IQueryable<TRelated> query = RelatedQuery<TRelated>(tracked).Where(predicate);
        return (descending ? query.OrderByDescending(orderBy) : query.OrderBy(orderBy)).ToListAsync(ct);
    }

    protected Task<List<TRelated>> LoadRelatedOrderedAsync<TRelated, TFirst, TSecond>(
        Expression<Func<TRelated, bool>> predicate, Expression<Func<TRelated, TFirst>> orderBy,
        Expression<Func<TRelated, TSecond>> thenBy, bool tracked, CancellationToken ct) where TRelated : class =>
        RelatedQuery<TRelated>(tracked).Where(predicate).OrderBy(orderBy).ThenBy(thenBy).ToListAsync(ct);

    protected Task<List<TEntity>> LoadDescendingWithAsync<TOrder>(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TOrder>> orderBy,
        CancellationToken ct, params Expression<Func<TEntity, object?>>[] navigations) =>
        WithNavigations(navigations).Where(predicate).OrderByDescending(orderBy).ToListAsync(ct);

    protected Task<List<TRelated>> LoadRelatedTopAsync<TRelated>(int take, bool tracked, CancellationToken ct)
        where TRelated : class => RelatedQuery<TRelated>(tracked).Take(take).ToListAsync(ct);

    // Used by a legacy staged child upsert which deliberately checks the local
    // tracker before the database (including not-yet-persisted choices).
    protected TRelated? FirstLocalOrPersistedRelated<TRelated>(Expression<Func<TRelated, bool>> predicate)
        where TRelated : class =>
        context.Set<TRelated>().Local.FirstOrDefault(predicate.Compile())
        ?? context.Set<TRelated>().FirstOrDefault(predicate);

    protected Task<List<TResult>> ProjectRelatedAsync<TRelated, TResult>(
        Expression<Func<TRelated, bool>> predicate, Expression<Func<TRelated, TResult>> projection, CancellationToken ct)
        where TRelated : class => context.Set<TRelated>().AsNoTracking().Where(predicate).Select(projection).ToListAsync(ct);

    protected void AddRelated<TRelated>(TRelated entity) where TRelated : class => context.Set<TRelated>().Add(entity);

    protected void RemoveRelated<TRelated>(TRelated entity) where TRelated : class => context.Set<TRelated>().Remove(entity);

    protected void RemoveRelatedRange<TRelated>(IEnumerable<TRelated> entities) where TRelated : class =>
        context.Set<TRelated>().RemoveRange(entities);

    protected Task<List<TEntity>> LoadTopWhereAsync(Expression<Func<TEntity, bool>> predicate, int take, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).Take(take).ToListAsync(ct);

    protected Task<List<TEntity>> LoadDescendingWhereAsync<TOrder>(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<TEntity, TOrder>> orderBy, int take, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).OrderByDescending(orderBy).Take(take).ToListAsync(ct);

    protected Task<List<TEntity>> LoadOrderedWhereAsync<TOrder, TThen>(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<TEntity, TOrder>> orderBy, Expression<Func<TEntity, TThen>> thenBy, int take, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).OrderBy(orderBy).ThenBy(thenBy).Take(take).ToListAsync(ct);

    protected Task<List<TEntity>> LoadOrderedWhereThenDescendingAsync<TOrder, TThen>(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<TEntity, TOrder>> orderBy, Expression<Func<TEntity, TThen>> thenBy, CancellationToken ct) =>
        context.Set<TEntity>().Where(predicate).OrderBy(orderBy).ThenByDescending(thenBy).ToListAsync(ct);

    private IQueryable<TRelated> RelatedQuery<TRelated>(bool tracked) where TRelated : class =>
        tracked ? context.Set<TRelated>() : context.Set<TRelated>().AsNoTracking();
}
