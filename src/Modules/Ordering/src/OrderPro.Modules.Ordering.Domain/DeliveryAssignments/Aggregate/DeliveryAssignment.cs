using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Domain.DeliveryAssignments;

public sealed class DeliveryAssignment : AggregateRoot<Guid>
{
    private DeliveryAssignment()
    {
    }

    private DeliveryAssignment(Guid id, Guid orderId, Guid driverId, DateTime assignedAtUtc)
        : base(id)
    {
        OrderId = orderId;
        DriverId = driverId;
        Status = DeliveryStatus.Assigned;
        AssignedAtUtc = assignedAtUtc;
    }

    public Guid OrderId { get; private set; }
    public Guid DriverId { get; private set; }
    public DeliveryStatus Status { get; private set; }
    public DateTime AssignedAtUtc { get; private set; }
    public string? ProofObjectKey { get; private set; }
    public string? ProofContentType { get; private set; }
    public string? RecipientName { get; private set; }
    public string? FailureReason { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Order Order { get; private set; } = null!;

    public static Result<DeliveryAssignment> Assign(Guid orderId, Guid driverId, DateTime now)
    {
        if (orderId == Guid.Empty || driverId == Guid.Empty)
        {
            return Result.Failure<DeliveryAssignment>(DeliveryErrors.IdentifiersRequired);
        }

        return new DeliveryAssignment(Guid.NewGuid(), orderId, driverId, now);
    }

    public Result Transition(
        DeliveryStatus next,
        string? objectKey,
        string? contentType,
        string? recipient,
        string? failure)
    {
        bool valid = (Status, next) switch
        {
            (DeliveryStatus.Assigned, DeliveryStatus.Accepted) => true,
            (DeliveryStatus.Accepted, DeliveryStatus.Started) => true,
            (DeliveryStatus.Started, DeliveryStatus.Delivered) => true,
            (DeliveryStatus.Assigned, DeliveryStatus.Failed) => true,
            (DeliveryStatus.Accepted, DeliveryStatus.Failed) => true,
            (DeliveryStatus.Started, DeliveryStatus.Failed) => true,
            _ => false
        };

        if (!valid)
        {
            return Result.Failure(DeliveryErrors.InvalidTransition);
        }

        if (next == DeliveryStatus.Delivered
            && (string.IsNullOrWhiteSpace(objectKey) || string.IsNullOrWhiteSpace(contentType)))
        {
            return Result.Failure(DeliveryErrors.ProofRequired);
        }

        if (next == DeliveryStatus.Failed && string.IsNullOrWhiteSpace(failure))
        {
            return Result.Failure(DeliveryErrors.FailureReasonRequired);
        }

        Status = next;
        ProofObjectKey = objectKey?.Trim();
        ProofContentType = contentType?.Trim();
        RecipientName = recipient?.Trim();
        FailureReason = failure?.Trim();
        return Result.Success();
    }
}
