using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.CreateStock;

public sealed record CreateStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    decimal OpeningQuantity,
    decimal QuarantinedQuantity,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<StockAdminResponse>;

internal sealed class CreateStockCommandValidator : AbstractValidator<CreateStockCommand>
{
    public CreateStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.OpeningQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.QuarantinedQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}

internal sealed class CreateStockCommandHandler(
    IWarehouseRepository warehouseRepository,
    IStockRepository stockRepository,
    IStockMovementRepository movementRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateStockCommand, StockAdminResponse>
{
    public async Task<Result<StockAdminResponse>> Handle(
        CreateStockCommand request,
        CancellationToken cancellationToken)
    {
        Stock? existing = await stockRepository.GetByProductWarehouseAsync(
            request.ProductId,
            request.WarehouseId,
            cancellationToken);

        if (existing is not null)
        {
            if (existing.OnHandQuantity != request.OpeningQuantity
                || existing.QuarantinedQuantity != request.QuarantinedQuantity)
            {
                return Result.Failure<StockAdminResponse>(InventoryErrors.IdempotencyConflict);
            }

            return Map(existing);
        }

        if (!await warehouseRepository.IsActiveAsync(request.WarehouseId, cancellationToken))
        {
            return Result.Failure<StockAdminResponse>(WarehouseErrors.NotFound(request.WarehouseId));
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result<Stock> create = Stock.Create(
            request.ProductId,
            request.WarehouseId,
            request.OpeningQuantity,
            request.QuarantinedQuantity,
            now);

        if (create.IsFailure)
        {
            return Result.Failure<StockAdminResponse>(create.Error);
        }

        Stock stock = create.Value;
        stockRepository.Insert(stock);

        if (request.OpeningQuantity > 0)
        {
            Result<StockMovement> movement = StockMovement.Create(
                stock,
                request.OpeningQuantity,
                "opening",
                "opening:" + request.IdempotencyKey,
                request.CorrelationId,
                now);

            if (movement.IsFailure)
            {
                return Result.Failure<StockAdminResponse>(movement.Error);
            }

            movementRepository.Insert(movement.Value);
        }

        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);

        return save.IsFailure ? Result.Failure<StockAdminResponse>(save.Error) : Map(stock);
    }

    private static StockAdminResponse Map(Stock stock) =>
        new(
            stock.Id,
            stock.OnHandQuantity,
            stock.ReservedQuantity,
            stock.QuarantinedQuantity,
            stock.AvailableQuantity,
            stock.IsActive,
            Convert.ToBase64String(stock.RowVersion ?? []),
            new StockProductRef(stock.ProductId, string.Empty, string.Empty),
            new StockNamedRef(stock.WarehouseId, string.Empty));
}
