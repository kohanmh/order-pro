namespace OrderPro.Modules.Ordering.Application.Abstractions.DiscountRecovery;

public interface IDiscountCommitRecoveryStore
{
    Task<DiscountCommitRecoveryMessage?> FindDeadLetterAsync(
        Guid outboxMessageId,
        CancellationToken cancellationToken);

    Task<bool> TryRequeueAsync(
        Guid outboxMessageId,
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken);
}

public sealed record DiscountCommitRecoveryMessage(Guid OrderId, Guid? ReservationId)
{
    public DiscountCommitRecoveryMessage() : this(Guid.Empty, null)
    {
    }
}
