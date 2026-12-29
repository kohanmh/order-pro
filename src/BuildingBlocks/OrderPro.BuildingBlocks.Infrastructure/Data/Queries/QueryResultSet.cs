using Dapper;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

/// <summary>Creates a typed mapping for one buffered result set in a read batch.</summary>
public static class QueryResultSet
{
    public static QueryResultSet<IReadOnlyList<TRow>> Read<TRow>() =>
        new(static async (reader, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.IsConsumed)
            {
                throw new InvalidOperationException("The read batch returned fewer result sets than its mapping requires.");
            }

            return (await reader.ReadAsync<TRow>(buffered: true)).AsList();
        });
}

/// <summary>
/// An immutable mapping that consumes result sets in order. Mapping functions receive only buffered results.
/// </summary>
public sealed class QueryResultSet<TResult>
{
    private readonly Func<SqlMapper.GridReader, CancellationToken, Task<TResult>> read;

    internal QueryResultSet(Func<SqlMapper.GridReader, CancellationToken, Task<TResult>> read)
    {
        this.read = read;
    }

    internal Task<TResult> ReadAsync(SqlMapper.GridReader reader, CancellationToken cancellationToken) =>
        read(reader, cancellationToken);

    /// <summary>Reads the next mapping after this mapping has completely buffered its results.</summary>
    public QueryResultSet<(TResult First, TNext Next)> Then<TNext>(QueryResultSet<TNext> next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return new(async (reader, cancellationToken) =>
        {
            TResult first = await ReadAsync(reader, cancellationToken);
            TNext following = await next.ReadAsync(reader, cancellationToken);
            return (first, following);
        });
    }

    /// <summary>Projects already buffered values into a result without access to persistence resources.</summary>
    public QueryResultSet<TOutput> Select<TOutput>(Func<TResult, TOutput> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return new(async (reader, cancellationToken) =>
        {
            TResult result = await ReadAsync(reader, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return map(result);
        });
    }
}
