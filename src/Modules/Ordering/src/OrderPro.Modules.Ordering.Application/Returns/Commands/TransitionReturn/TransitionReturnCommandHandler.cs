using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.TransitionReturn;

internal sealed class TransitionReturnCommandHandler(
    IReturnRequestRepository returns,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<TransitionReturnCommand, ReturnStateResponse>
{
    public async Task<Result<ReturnStateResponse>> Handle(
        TransitionReturnCommand request,
        CancellationToken cancellationToken)
    {
        string action = request.Action.Trim().ToLowerInvariant();
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "transition_return",
            request.IdempotencyKey,
            new { request.ReturnId, Action = action },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<ReturnStateResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            if (evaluated.Value.ResourceId != request.ReturnId)
            {
                return Result.Failure<ReturnStateResponse>(Ordering.Domain.OrderingErrors.IdempotencyConflict);
            }

            ReturnRequest? replayed = await returns.GetAsync(request.ReturnId, cancellationToken);
            return replayed is null
                ? Result.Failure<ReturnStateResponse>(ReturnErrors.NotFound(request.ReturnId))
                : ReturnMaps.State(replayed, true);
        }

        ReturnRequest? value = await returns.GetAsync(request.ReturnId, cancellationToken);
        if (value is null)
        {
            return Result.Failure<ReturnStateResponse>(ReturnErrors.NotFound(request.ReturnId));
        }

        Result version = RowVersionParser.EnsureMatch(value.RowVersion, request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<ReturnStateResponse>(version.Error);
        }

        Result transitioned = value.Transition(action);
        if (transitioned.IsFailure)
        {
            return Result.Failure<ReturnStateResponse>(transitioned.Error);
        }

        OrderingIdempotency.Claim(operations, evaluated.Value, "transition_return", value.Id, clock.UtcNow);
        Result save = await unitOfWork.SaveAsync(
            ReturnErrors.ConcurrencyConflict,
            ReturnErrors.Conflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<ReturnStateResponse>(save.Error)
            : ReturnMaps.State(value, false);
    }
}
