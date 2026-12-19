using System.Linq.Expressions;

namespace OrderPro.BuildingBlocks.Domain;

/// <summary>Common persistence operations for command repositories.</summary>
public interface ICommandRepository<TEntity, TId>
    where TEntity : AggregateRoot<TId>
    where TId : notnull
{
    Task<TEntity?> GetByIdAsync(TId id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    void Add(TEntity entity);

    void Delete(TEntity entity);

}
