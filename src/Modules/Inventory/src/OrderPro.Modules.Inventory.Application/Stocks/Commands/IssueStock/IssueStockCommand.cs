using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.IssueStock;

public sealed record IssueStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string IdempotencyKey,
    Guid CorrelationId,
    string RowVersion) : ICommand<InventoryOperationResponse>;

internal sealed class IssueStockCommandValidator : AbstractValidator<IssueStockCommand>
{
    public IssueStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).NotEqual(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CorrelationId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

internal sealed class IssueStockCommandHandler(
    IStockRepository stocks,
    IStockMovementRepository movements,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<IssueStockCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        IssueStockCommand request,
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
            "issue",
            -Math.Abs(request.Quantity),
            cancellationToken);
}
