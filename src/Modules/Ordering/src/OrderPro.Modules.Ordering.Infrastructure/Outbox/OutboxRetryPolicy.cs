using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

namespace OrderPro.Modules.Ordering.Infrastructure.Outbox;

internal static class OutboxRetryPolicy
{
    internal static (DateTime? ProcessedOnUtc, DateTime? NextAttemptAtUtc, DateTime? DeadLetteredAtUtc)
        Decide(Exception? error, int attempt, int maxAttempts, DateTime now)
    {
        if (error is null)
        {
            return (now, null, null);
        }

        bool terminal = error is DiscountCommitException commit && commit.IsTerminal;
        if (terminal || attempt >= Math.Max(1, maxAttempts))
        {
            return (null, null, now);
        }

        DateTime next = now.AddSeconds(Math.Min(3600, 30 * Math.Pow(2, Math.Min(attempt - 1, 7))));
        return (null, next, null);
    }
}
