using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Infrastructure.Outbox;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class OutboxRetryPolicyTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Success_marks_message_processed()
    {
        (DateTime? ProcessedOnUtc, DateTime? NextAttemptAtUtc, DateTime? DeadLetteredAtUtc) decision =
            OutboxRetryPolicy.Decide(null, 1, 10, Now);
        Assert.Equal(Now, decision.ProcessedOnUtc);
        Assert.Null(decision.NextAttemptAtUtc);
        Assert.Null(decision.DeadLetteredAtUtc);
    }

    [Fact]
    public void Transient_commit_failure_is_retried_without_marking_processed()
    {
        (DateTime? ProcessedOnUtc, DateTime? NextAttemptAtUtc, DateTime? DeadLetteredAtUtc) decision =
            OutboxRetryPolicy.Decide(new HttpRequestException(), 1, 10, Now);
        Assert.Null(decision.ProcessedOnUtc);
        Assert.Equal(Now.AddSeconds(30), decision.NextAttemptAtUtc);
        Assert.Null(decision.DeadLetteredAtUtc);
    }

    [Fact]
    public void Terminal_commit_failure_is_dead_lettered_immediately()
    {
        (DateTime? ProcessedOnUtc, DateTime? NextAttemptAtUtc, DateTime? DeadLetteredAtUtc) decision =
            OutboxRetryPolicy.Decide(new DiscountCommitException("terminal", true), 1, 10, Now);
        Assert.Null(decision.ProcessedOnUtc);
        Assert.Null(decision.NextAttemptAtUtc);
        Assert.Equal(Now, decision.DeadLetteredAtUtc);
    }

    [Fact]
    public void Repeated_transient_failure_is_dead_lettered_at_limit()
    {
        (DateTime? ProcessedOnUtc, DateTime? NextAttemptAtUtc, DateTime? DeadLetteredAtUtc) decision =
            OutboxRetryPolicy.Decide(new TimeoutException(), 10, 10, Now);
        Assert.Null(decision.ProcessedOnUtc);
        Assert.Null(decision.NextAttemptAtUtc);
        Assert.Equal(Now, decision.DeadLetteredAtUtc);
    }
}
