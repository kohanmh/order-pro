using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Explicit recheck eligibility is selected by the owning business preparation path, not guessed from exceptions.
public enum IdempotencyRecheckMode
{
    None,
    CommittedPrimary,
    PrimaryEvidence,
    PrimaryAndSecondaryEvidence
}

public sealed class IdempotencyPreparation<T>
{
    private IdempotencyPreparation(Result<T> result, IdempotencyRecheckMode recheck)
    {
        Outcome = result;
        Recheck = recheck;
    }

    internal Result<T> Outcome { get; }
    internal IdempotencyRecheckMode Recheck { get; }

    public static IdempotencyPreparation<T> Ready(T value) => new(Result.Success(value), IdempotencyRecheckMode.None);
    public static IdempotencyPreparation<T> Reject(Error error) => new(Result.Failure<T>(error), IdempotencyRecheckMode.None);
    public static IdempotencyPreparation<T> RejectAndRecheck(Error error, IdempotencyRecheckMode recheck)
    {
        if (recheck is not (IdempotencyRecheckMode.CommittedPrimary or IdempotencyRecheckMode.PrimaryEvidence or IdempotencyRecheckMode.PrimaryAndSecondaryEvidence))
        {
            throw new ArgumentOutOfRangeException(nameof(recheck));
        }
        return new(Result.Failure<T>(error), recheck);
    }
}

// Unit-like marker for preparations with no additional response data.
public readonly record struct PreparedOperation;

// A read-only preparation capability. It never reserves, completes, or exposes raw receipt status.
public sealed class IdempotencyPreparationContext
{
    private readonly Func<CancellationToken, Task<Result>>? checkSecondary;
    private readonly object gate = new();
    private bool active = true;
    private Task<Result>? pending;

    internal IdempotencyPreparationContext(Func<CancellationToken, Task<Result>>? checkSecondary) =>
        this.checkSecondary = checkSecondary;

    public Task<Result> CheckSecondaryAsync(CancellationToken cancellationToken)
    {
        lock (gate)
        {
            if (!active || checkSecondary is null || pending is not null)
            {
                throw new InvalidOperationException("A secondary preparation key can only be checked once in its active preparation.");
            }
            pending = checkSecondary(cancellationToken);
            return pending;
        }
    }

    internal async Task SealAsync()
    {
        Task<Result>? outstanding = Close();
        if (outstanding is not null)
        {
            bool notAwaited = !outstanding.IsCompleted;
            await outstanding;
            if (notAwaited)
            {
                throw new InvalidOperationException("Await the secondary inspection before leaving preparation.");
            }
        }
    }

    internal async Task AbortAsync()
    {
        Task<Result>? outstanding = Close();
        if (outstanding is not null)
        {
            await ((Task)outstanding).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private Task<Result>? Close()
    {
        lock (gate)
        {
            active = false;
            return pending;
        }
    }
}

// Only the transaction owner may call the bound reservation callback; it owns transaction, rollback and commit.
public delegate Task<TResult> IdempotencyReservedMutation<TModule, TResult>(
    Func<IIdempotencyReservationScope<TModule>, CancellationToken, Task<TResult>> mutate,
    CancellationToken cancellationToken) where TResult : Result;
