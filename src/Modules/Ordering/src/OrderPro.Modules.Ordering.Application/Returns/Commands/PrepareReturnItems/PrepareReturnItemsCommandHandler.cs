using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Domain.ReturnRequests.ReturnLines;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.PrepareReturnItems;

internal sealed class PrepareReturnItemsCommandHandler(
    IReturnRequestCommandRepository returns,
    IReturnItemCommandRepository items,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork) : ICommandHandler<PrepareReturnItemsCommand, PrepareReturnItemsResponse>
{
    public async Task<Result<PrepareReturnItemsResponse>> Handle(
        PrepareReturnItemsCommand request,
        CancellationToken cancellationToken)
    {
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "prepare_return_items",
            request.IdempotencyKey,
            new
            {
                returnId = request.ReturnId,
                Items = request.Items.OrderBy(x => x.OrderLineId)
                    .Select(x => new { x.OrderLineId, x.Quantity, x.Condition, x.Resolution, x.LotNumber, x.Notes })
            },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<PrepareReturnItemsResponse>(evaluated.Error);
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
                    return Result.Failure<PrepareReturnItemsResponse>(ReturnErrors.NotFound(request.ReturnId));
                }

                if (value.Status is not ("requested" or "approved"))
                {
                    return Result.Failure<PrepareReturnItemsResponse>(ReturnErrors.ItemsImmutable);
                }

                foreach (PrepareReturnItem item in request.Items)
                {
                    if (!Enum.TryParse(item.Condition, true, out ReturnItemCondition condition)
                        || !Enum.TryParse(item.Resolution, true, out ReturnResolution resolution))
                    {
                        return Result.Failure<PrepareReturnItemsResponse>(ReturnErrors.InvalidCondition);
                    }

                    ReturnLine? line = value.Lines.SingleOrDefault(x => x.OrderLineId == item.OrderLineId);
                    if (line is null)
                    {
                        return Result.Failure<PrepareReturnItemsResponse>(ReturnErrors.OrderLineMismatch);
                    }

                    if (item.Quantity > line.Quantity)
                    {
                        return Result.Failure<PrepareReturnItemsResponse>(ReturnErrors.QuantityExceedsRequest);
                    }

                    Result<ReturnItem> created = ReturnItem.Create(
                        request.ReturnId,
                        item.OrderLineId,
                        item.Quantity,
                        condition,
                        resolution,
                        item.LotNumber,
                        item.Notes);
                    if (created.IsFailure)
                    {
                        return Result.Failure<PrepareReturnItemsResponse>(created.Error);
                    }

                    items.Add(created.Value);
                }

                claim(request.ReturnId);

                Result save = await unitOfWork.SaveAsync(
                    ReturnErrors.ConcurrencyConflict,
                    ReturnErrors.Conflict,
                    ct);

                return save.IsFailure
                    ? Result.Failure<PrepareReturnItemsResponse>(save.Error)
                    : new PrepareReturnItemsResponse(request.ReturnId, false);
            },
            ReplayAsync, ReturnErrors.ConcurrencyConflict, ReturnErrors.Conflict, cancellationToken);

        Task<Result<PrepareReturnItemsResponse>> ReplayAsync(Guid replayId, CancellationToken ct) =>
            Task.FromResult<Result<PrepareReturnItemsResponse>>(new PrepareReturnItemsResponse(request.ReturnId, true));
    }
}
