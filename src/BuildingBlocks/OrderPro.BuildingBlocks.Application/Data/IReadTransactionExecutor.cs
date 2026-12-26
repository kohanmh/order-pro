namespace OrderPro.BuildingBlocks.Application.Data;

/// <summary>Runs a registered module read and keeps its locks until the continuation finishes.</summary>
#pragma warning disable S2326 // The module marker selects a distinct scoped service.
public interface IReadTransactionExecutor<TModule>
{
    Task<TResult> ExecuteAsync<TValue, TResult>(
        object parameters,
        Func<TValue, CancellationToken, Task<TResult>> continuation,
        CancellationToken cancellationToken);
}
#pragma warning restore S2326
