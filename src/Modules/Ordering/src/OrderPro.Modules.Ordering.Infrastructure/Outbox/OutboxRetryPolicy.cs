using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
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
    internal static DomainDeliveryFailure Classify(Exception error, int attempt)
    {
        bool terminal = error is DiscountCommitException commit && commit.IsTerminal;
        string reason = error is DiscountCommitException classified
            ? "Discount reservation commit failed: " + string.Concat(classified.ErrorCode.Take(100).Where(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'))
            : error.GetType().Name;
        int delay = (int)Math.Min(3_600_000, 30_000 * Math.Pow(2, Math.Min(attempt - 1, 7)));
        return new DomainDeliveryFailure(terminal, delay, reason);
    }
}