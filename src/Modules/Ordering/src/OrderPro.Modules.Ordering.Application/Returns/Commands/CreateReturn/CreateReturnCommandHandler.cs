using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Domain.ReturnRequests.ReturnLines;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.CreateReturn;

internal sealed class CreateReturnCommandHandler(
    IOrderCommandRepository orders,
    IReturnRequestCommandRepository returns,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CreateReturnCommand, ReturnStateResponse>
{
    public async Task<Result<ReturnStateResponse>> Handle(
        CreateReturnCommand request,
        CancellationToken cancellationToken)
    {
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "create_return",
            request.IdempotencyKey,
            new
            {
                request.OrderId,
                Lines = request.Lines.OrderBy(x => x.OrderLineId)
                    .Select(x => new { x.OrderLineId, x.Quantity, x.Reason, x.Resolution })
            },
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
                Order? order = await orders.GetByIdAsync(request.OrderId, ct);
                if (order is null)
                {
                    return Result.Failure<ReturnStateResponse>(OrderErrors.NotFound(request.OrderId));
                }

                if (order.Status != OrderStatus.Delivered)
                {
                    return Result.Failure<ReturnStateResponse>(ReturnErrors.RequiresDeliveredOrder);
                }

                List<ReturnLine> lines = [];
                foreach (CreateReturnLine requested in request.Lines)
                {
                    OrderLine? ordered = order.Lines.SingleOrDefault(x => x.Id == requested.OrderLineId);
                    if (ordered is null)
                    {
                        return Result.Failure<ReturnStateResponse>(ReturnErrors.LineNotFound);
                    }

                    if (requested.Quantity > ordered.Quantity)
                    {
                        return Result.Failure<ReturnStateResponse>(ReturnErrors.QuantityExceedsRequest);
                    }

                    Result<ReturnLine> line = ReturnLine.Create(
                        requested.OrderLineId,
                        requested.Quantity,
                        ordered.ProductNameSnapshot,
                        ordered.ProductSkuSnapshot,
                        ordered.UnitPriceMinorUnits,
                        requested.Reason,
                        requested.Resolution);
                    if (line.IsFailure)
                    {
                        return Result.Failure<ReturnStateResponse>(line.Error);
                    }

                    lines.Add(line.Value);
                }

                Result<ReturnRequest> created = ReturnRequest.Create(
                    order.Id,
                    order.CustomerId,
                    evaluated.Value.Key,
                    lines,
                    clock.UtcNow);
                if (created.IsFailure)
                {
                    return Result.Failure<ReturnStateResponse>(created.Error);
                }

                ReturnRequest requestEntity = created.Value;
                returns.Add(requestEntity);
                claim(requestEntity.Id);

                Result save = await unitOfWork.SaveAsync(
                    ReturnErrors.ConcurrencyConflict,
                    ReturnErrors.Conflict,
                    ct);

                return save.IsFailure
                    ? Result.Failure<ReturnStateResponse>(save.Error)
                    : ReturnMaps.State(requestEntity, false);
            },
            ReplayAsync, ReturnErrors.ConcurrencyConflict, ReturnErrors.Conflict, cancellationToken);

        async Task<Result<ReturnStateResponse>> ReplayAsync(Guid replayId, CancellationToken ct)
        {
            ReturnRequest? existing = await returns.GetByIdAsync(replayId, ct);
            return existing is null
                ? Result.Failure<ReturnStateResponse>(ReturnErrors.NotFound(replayId))
                : ReturnMaps.State(existing, true);
        }
    }
}
