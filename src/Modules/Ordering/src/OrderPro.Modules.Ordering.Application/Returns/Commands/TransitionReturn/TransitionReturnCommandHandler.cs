using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.TransitionReturn;

internal sealed class TransitionReturnCommandHandler(
    IReturnRequestCommandRepository returns,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork) : ICommandHandler<TransitionReturnCommand, ReturnStateResponse>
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
            return await ReplayAsync(evaluated.Value.ResourceId, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                ReturnRequest? value = await returns.GetByIdAsync(request.ReturnId, ct);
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

                claim(value.Id);
                Result save = await unitOfWork.SaveAsync(
                    ReturnErrors.ConcurrencyConflict,
                    ReturnErrors.Conflict,
                    ct);

                return save.IsFailure
                    ? Result.Failure<ReturnStateResponse>(save.Error)
                    : ReturnMaps.State(value, false);
            },
            ReplayAsync, ReturnErrors.ConcurrencyConflict, ReturnErrors.Conflict, cancellationToken);

        async Task<Result<ReturnStateResponse>> ReplayAsync(Guid replayId, CancellationToken ct)
        {
            if (replayId != request.ReturnId)
            {
                return Result.Failure<ReturnStateResponse>(Ordering.Domain.OrderingErrors.IdempotencyConflict);
            }

            ReturnRequest? replayed = await returns.GetByIdAsync(request.ReturnId, ct);
            return replayed is null
                ? Result.Failure<ReturnStateResponse>(ReturnErrors.NotFound(request.ReturnId))
                : ReturnMaps.State(replayed, true);
        }
    }
}
