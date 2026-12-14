using System.Collections.Concurrent;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed class SuggestionRequestLookup<TKey, TValue> where TKey : notnull
{
    private readonly ConcurrentDictionary<TKey, Lazy<Task<Result<TValue>>>> entries = new();
    private int loadCount;

    public int LoadCount => Volatile.Read(ref loadCount);

    public Task<Result<TValue>> GetAsync(TKey key, Func<Task<Result<TValue>>> load) =>
        entries.GetOrAdd(key, _ => new Lazy<Task<Result<TValue>>>(async () =>
        {
            Interlocked.Increment(ref loadCount);
            return await load();
        })).Value;

    public void Seed(TKey key, TValue value) =>
        entries.TryAdd(key, new Lazy<Task<Result<TValue>>>(() => Task.FromResult(Result.Success(value))));
}
