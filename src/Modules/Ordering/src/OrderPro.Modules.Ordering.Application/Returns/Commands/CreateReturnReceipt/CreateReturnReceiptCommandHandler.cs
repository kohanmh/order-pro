using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.CreateReturnReceipt;

internal sealed class CreateReturnReceiptCommandHandler(
    IReturnRequestCommandRepository returns,
    IReturnItemCommandRepository items,
    IReturnReceiptCommandRepository receipts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CreateReturnReceiptCommand, ReturnReceiptResponse>
{
    public Task<Result<ReturnReceiptResponse>> Handle(
        CreateReturnReceiptCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            token => ExecuteAsync(request, token),
            ReturnErrors.ConcurrencyConflict,
            ReturnErrors.Conflict,
            cancellationToken);

    private async Task<Result<ReturnReceiptResponse>> ExecuteAsync(
        CreateReturnReceiptCommand request,
        CancellationToken cancellationToken)
    {
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "create_return_receipt",
            request.IdempotencyKey,
            new
            {
                returnId = request.ReturnId,
                Number = request.ReceiptNumber.Trim().ToUpperInvariant(),
                request.WarehouseId,
                Lines = request.Lines.OrderBy(x => x.ReturnItemId)
                    .Select(x => new
                    {
                        x.ReturnItemId,
                        x.Quantity,
                        x.InspectedCondition,
                        x.OriginalLotId,
                        x.ReceivedLotId,
                        x.Notes
                    })
            },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<ReturnReceiptResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            return await LoadAsync(evaluated.Value.ResourceId, true, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteWithinTransactionAsync(
            operations, IdempotencyDecision.Proceed() with { Definition = evaluated.Value.Definition },
            async (claim, ct) =>
            {
                ReturnRequest? value = await returns.GetByIdAsync(request.ReturnId, ct);
                if (value is null)
                {
                    return Result.Failure<ReturnReceiptResponse>(ReturnErrors.NotFound(request.ReturnId));
                }

                if (value.Status != "approved")
                {
                    return Result.Failure<ReturnReceiptResponse>(ReturnErrors.NotApproved);
                }

                DateTime now = clock.UtcNow;
                Result<ReturnReceipt> created = ReturnReceipt.Create(
                    request.ReceiptNumber,
                    request.ReturnId,
                    request.WarehouseId,
                    request.ActorId,
                    now);
                if (created.IsFailure)
                {
                    return Result.Failure<ReturnReceiptResponse>(created.Error);
                }

                ReturnReceipt receipt = created.Value;
                receipts.Add(receipt);

                IReadOnlyList<ReturnItem> returnItems = await items.ListByReturnAsync(request.ReturnId, ct);
                List<ReturnReceiptLine> lines = [];
                foreach (CreateReturnReceiptLine line in request.Lines)
                {
                    if (!Enum.TryParse(line.InspectedCondition, true, out ReturnItemCondition condition))
                    {
                        return Result.Failure<ReturnReceiptResponse>(ReturnErrors.InvalidCondition);
                    }

                    ReturnItem? item = returnItems.SingleOrDefault(x => x.Id == line.ReturnItemId);
                    if (item is null)
                    {
                        return Result.Failure<ReturnReceiptResponse>(ReturnErrors.ItemNotFound(line.ReturnItemId));
                    }

                    Result received = item.Receive(line.Quantity);
                    if (received.IsFailure)
                    {
                        return Result.Failure<ReturnReceiptResponse>(received.Error);
                    }

                    Result<ReturnReceiptLine> receiptLine = ReturnReceiptLine.Create(
                        receipt.Id,
                        item.Id,
                        line.Quantity,
                        condition,
                        line.OriginalLotId,
                        line.ReceivedLotId,
                        line.Notes);
                    if (receiptLine.IsFailure)
                    {
                        return Result.Failure<ReturnReceiptResponse>(receiptLine.Error);
                    }

                    receipts.InsertLine(receiptLine.Value);
                    lines.Add(receiptLine.Value);
                }

                if (returnItems.Count > 0 && returnItems.All(x => x.ReceivedQuantity == x.Quantity))
                {
                    Result transitioned = value.Transition("receive");
                    if (transitioned.IsFailure)
                    {
                        return Result.Failure<ReturnReceiptResponse>(transitioned.Error);
                    }
                }

                claim(receipt.Id);
                return ReturnMaps.Receipt(receipt, lines, false);
            },
            (replayId, ct) => LoadAsync(replayId, true, ct), cancellationToken);
    }

    private async Task<Result<ReturnReceiptResponse>> LoadAsync(
        Guid receiptId,
        bool replayed,
        CancellationToken cancellationToken)
    {
        ReturnReceipt? receipt = await receipts.GetByIdAsync(receiptId, cancellationToken);
        if (receipt is null)
        {
            return Result.Failure<ReturnReceiptResponse>(ReturnErrors.NotFound(receiptId));
        }

        IReadOnlyList<ReturnReceiptLine> lines = await receipts.ListLinesAsync(receiptId, cancellationToken);
        return ReturnMaps.Receipt(receipt, lines, replayed);
    }
}
