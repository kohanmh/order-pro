using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.TransferStock;

public sealed record TransferStockCommand(
    Guid ProductId,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    decimal Quantity,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<InventoryOperationResponse>;

internal sealed class TransferStockCommandValidator : AbstractValidator<TransferStockCommand>
{
    public TransferStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.SourceWarehouseId).NotEmpty();
        RuleFor(x => x.DestinationWarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}

internal sealed class TransferStockCommandHandler(
    IStockRepository stocks,
    IStockMovementRepository movements,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<TransferStockCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        TransferStockCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            if (request.SourceWarehouseId == request.DestinationWarehouseId)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.InvalidTransfer);
            }

            string outKey = "transfer-out:" + request.IdempotencyKey.Trim();
            StockMovement? replay = await movements.GetByIdempotencyKeyAsync(outKey, ct);
            if (replay is not null)
            {
                return new InventoryOperationResponse(request.CorrelationId, "transfer", true);
            }

            Stock? source = await stocks.GetByProductWarehouseAsync(
                request.ProductId,
                request.SourceWarehouseId,
                ct);
            Stock? target = await stocks.GetByProductWarehouseAsync(
                request.ProductId,
                request.DestinationWarehouseId,
                ct);

            if (source is null || target is null)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.StockNotFound);
            }

            DateTime now = clock.UtcNow;
            Result sourceChange = source.ChangeOnHand(-request.Quantity, now);
            if (sourceChange.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(sourceChange.Error);
            }

            Result targetChange = target.ChangeOnHand(request.Quantity, now);
            if (targetChange.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(targetChange.Error);
            }

            Result<StockMovement> outbound = StockMovement.Create(
                source,
                request.Quantity,
                "transfer_out",
                outKey,
                request.CorrelationId,
                now);
            Result<StockMovement> inbound = StockMovement.Create(
                target,
                request.Quantity,
                "transfer_in",
                "transfer-in:" + request.IdempotencyKey.Trim(),
                request.CorrelationId,
                now);

            if (outbound.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(outbound.Error);
            }

            if (inbound.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(inbound.Error);
            }

            movements.Insert(outbound.Value);
            movements.Insert(inbound.Value);
            return new InventoryOperationResponse(request.CorrelationId, "transfer", false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
