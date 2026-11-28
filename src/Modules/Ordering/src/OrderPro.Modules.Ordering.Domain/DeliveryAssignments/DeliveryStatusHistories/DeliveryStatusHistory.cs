using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;

namespace OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;

public sealed class DeliveryStatusHistory
{
    private DeliveryStatusHistory()
    {
    }

    private DeliveryStatusHistory(
        Guid id,
        Guid assignmentId,
        Guid driverId,
        DeliveryStatus fromStatus,
        DeliveryStatus toStatus,
        string operation,
        DateTime now)
    {
        Id = id;
        AssignmentId = assignmentId;
        DriverId = driverId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        ClientOperationId = operation;
        OccurredAtUtc = now;
    }

    public Guid Id { get; private set; }
    public Guid AssignmentId { get; private set; }
    public Guid DriverId { get; private set; }
    public DeliveryStatus FromStatus { get; private set; }
    public DeliveryStatus ToStatus { get; private set; }
    public string ClientOperationId { get; private set; } = null!;
    public DateTime OccurredAtUtc { get; private set; }

    public static DeliveryStatusHistory Create(
        Guid assignmentId,
        Guid driverId,
        DeliveryStatus fromStatus,
        DeliveryStatus toStatus,
        string operation,
        DateTime now)
    {
        return new DeliveryStatusHistory(
            Guid.NewGuid(),
            assignmentId,
            driverId,
            fromStatus,
            toStatus,
            operation.Trim(),
            now);
    }
}
