using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// The default plan only checks the primary receipt. Advanced plans explicitly bind an independent
// secondary key, an authorized replay recheck, and an eligible post-transaction result classifier.
public sealed class IdempotencyPreflightPlan<TModule, TResult> where TResult : Result
{
    public static IdempotencyPreflightPlan<TModule, TResult> Primary { get; } = new();

    private IdempotencyPreflightPlan() { }

    public IdempotencyPreflightPlan(IdempotencyExecution<TModule, Result> secondary,
        Func<CancellationToken, Task<Result>> authorizeRecheck, Func<TResult, IdempotencyRecheckMode> afterTransaction)
    {
        Secondary = secondary ?? throw new ArgumentNullException(nameof(secondary));
        AuthorizeRecheck = authorizeRecheck ?? throw new ArgumentNullException(nameof(authorizeRecheck));
        AfterTransaction = afterTransaction ?? throw new ArgumentNullException(nameof(afterTransaction));
    }

    internal IdempotencyExecution<TModule, Result>? Secondary { get; }
    internal Func<CancellationToken, Task<Result>>? AuthorizeRecheck { get; }
    internal Func<TResult, IdempotencyRecheckMode>? AfterTransaction { get; }
}
