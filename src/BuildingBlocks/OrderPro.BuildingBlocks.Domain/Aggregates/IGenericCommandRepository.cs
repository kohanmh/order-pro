using System.Linq.Expressions;

namespace OrderPro.BuildingBlocks.Domain;

/// <summary>Common persistence operations for command repositories.</summary>
public interface IGenericCommandRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : notnull
{
    Task<TEntity?> GetByIdAsync(TId id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    void Add(TEntity entity);

    void Delete(TEntity entity);

}
