using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.ReceiveStock;

public sealed record ReceiveStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string IdempotencyKey,
    Guid CorrelationId,
    string RowVersion) : ICommand<InventoryOperationResponse>;

internal sealed class ReceiveStockCommandValidator : AbstractValidator<ReceiveStockCommand>
{
    public ReceiveStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).NotEqual(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CorrelationId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

internal sealed class ReceiveStockCommandHandler(
    IStockRepository stocks,
    IStockMovementRepository movements,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<ReceiveStockCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        ReceiveStockCommand request,
        CancellationToken cancellationToken) =>
        StockLedger.ChangeAsync(
            stocks,
            movements,
            unitOfWork,
            clock,
            request.ProductId,
            request.WarehouseId,
            request.Quantity,
            request.IdempotencyKey,
            request.CorrelationId,
            request.RowVersion,
            "receipt",
            Math.Abs(request.Quantity),
            cancellationToken);
}
