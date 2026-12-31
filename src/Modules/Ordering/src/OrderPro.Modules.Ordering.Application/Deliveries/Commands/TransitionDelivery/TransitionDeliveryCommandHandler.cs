using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Deliveries;

namespace OrderPro.Modules.Ordering.Application.Deliveries.Commands.TransitionDelivery;

internal sealed class TransitionDeliveryCommandHandler(
    IDeliveryAssignmentCommandRepository assignments,
    IDeliveryStatusHistoryCommandRepository history,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<TransitionDeliveryCommand, DeliveryAssignmentResponse>
{
    public async Task<Result<DeliveryAssignmentResponse>> Handle(
        TransitionDeliveryCommand request,
        CancellationToken cancellationToken)
    {
        DeliveryStatusHistory? prior = await history.GetByOperationAsync(request.ClientOperationId, cancellationToken);
        if (prior is not null)
        {
            DeliveryAssignment? replayed = await assignments.GetByIdAsync(prior.AssignmentId, cancellationToken);
            return replayed is null || replayed.DriverId != request.DriverId
                ? Result.Failure<DeliveryAssignmentResponse>(DeliveryErrors.NotFound(prior.AssignmentId))
                : Map(replayed);
        }

        DeliveryAssignment? assignment = await assignments.GetByIdAsync(request.AssignmentId, cancellationToken);
        if (assignment is null || assignment.DriverId != request.DriverId)
        {
            return Result.Failure<DeliveryAssignmentResponse>(DeliveryErrors.NotFound(request.AssignmentId));
        }

        if (!Enum.TryParse(request.Action, true, out DeliveryStatus next))
        {
            return Result.Failure<DeliveryAssignmentResponse>(DeliveryErrors.InvalidAction);
        }

        DeliveryStatus from = assignment.Status;
        Result transitioned = assignment.Transition(
            next,
            request.ProofObjectKey,
            request.ProofContentType,
            request.RecipientName,
            request.FailureReason);
        if (transitioned.IsFailure)
        {
            return Result.Failure<DeliveryAssignmentResponse>(transitioned.Error);
        }

        history.Add(DeliveryStatusHistory.Create(
            assignment.Id,
            request.DriverId,
            from,
            next,
            request.ClientOperationId,
            clock.UtcNow));

        Result saved = await unitOfWork.SaveAsync(
            DeliveryErrors.ConcurrencyConflict,
            DeliveryErrors.Conflict,
            cancellationToken);
        return saved.IsFailure ? Result.Failure<DeliveryAssignmentResponse>(saved.Error) : Map(assignment);
    }

    private static DeliveryAssignmentResponse Map(DeliveryAssignment assignment) =>
        new(
            assignment.Id,
            assignment.OrderId,
            OrderingStatusDisplay.Delivery(assignment.Status),
            assignment.ProofObjectKey,
            assignment.FailureReason);
}
