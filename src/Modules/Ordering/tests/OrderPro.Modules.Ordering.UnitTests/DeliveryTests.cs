using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class DeliveryTests
{
    [Fact]
    public void DeliveryRequiresOrderedLifecycleAndPodReference()
    {
        DateTime now = DateTime.UtcNow;
        DeliveryAssignment assignment = OrderingFactory.Value(
            DeliveryAssignment.Assign(Guid.NewGuid(), Guid.NewGuid(), now));

        Assert.True(assignment.Transition(DeliveryStatus.Accepted, null, null, null, null).IsSuccess);
        Assert.True(assignment.Transition(DeliveryStatus.Started, null, null, null, null).IsSuccess);

        Result missingProof = assignment.Transition(DeliveryStatus.Delivered, null, null, null, null);
        Assert.True(missingProof.IsFailure);
        Assert.Equal(DeliveryErrors.ProofRequired.Code, missingProof.Error.Code);

        Assert.True(assignment.Transition(
            DeliveryStatus.Delivered,
            "pod/tenant/order/photo.jpg",
            "image/jpeg",
            "گیرنده",
            null).IsSuccess);
        Assert.Equal(DeliveryStatus.Delivered, assignment.Status);
        Assert.Equal("pod/tenant/order/photo.jpg", assignment.ProofObjectKey);
    }

    [Fact]
    public void FailureRequiresReason()
    {
        DateTime now = DateTime.UtcNow;
        DeliveryAssignment assignment = OrderingFactory.Value(
            DeliveryAssignment.Assign(Guid.NewGuid(), Guid.NewGuid(), now));

        Result missingReason = assignment.Transition(DeliveryStatus.Failed, null, null, null, null);
        Assert.True(missingReason.IsFailure);
        Assert.Equal(DeliveryErrors.FailureReasonRequired.Code, missingReason.Error.Code);

        Assert.True(assignment.Transition(DeliveryStatus.Failed, null, null, null, "نشانی پیدا نشد").IsSuccess);
        Assert.Equal(DeliveryStatus.Failed, assignment.Status);
    }

    [Fact]
    public void StatusHistoryPreservesClientOperation()
    {
        string operation = Guid.NewGuid().ToString("N");
        var history = DeliveryStatusHistory.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DeliveryStatus.Assigned,
            DeliveryStatus.Accepted,
            operation,
            DateTime.UtcNow);

        Assert.Equal(operation, history.ClientOperationId);
    }
}
