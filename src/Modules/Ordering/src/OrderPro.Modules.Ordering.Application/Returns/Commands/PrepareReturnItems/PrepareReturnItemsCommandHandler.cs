using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Domain.ReturnRequests.ReturnLines;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.PrepareReturnItems;

internal sealed class PrepareReturnItemsCommandHandler(
    IReturnRequestRepository returns,
    IReturnItemRepository items,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<PrepareReturnItemsCommand, PrepareReturnItemsResponse>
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
            return new PrepareReturnItemsResponse(request.ReturnId, true);
        }

        ReturnRequest? value = await returns.GetAsync(request.ReturnId, cancellationToken);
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

            items.Insert(created.Value);
        }

        OrderingIdempotency.Claim(
            operations,
            evaluated.Value,
            "prepare_return_items",
            request.ReturnId,
            clock.UtcNow);

        Result save = await unitOfWork.SaveAsync(
            ReturnErrors.ConcurrencyConflict,
            ReturnErrors.Conflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<PrepareReturnItemsResponse>(save.Error)
            : new PrepareReturnItemsResponse(request.ReturnId, false);
    }
}
