using FluentValidation;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.ArchiveStock;

public sealed record ArchiveStockCommand(Guid StockId) : ICommand;

internal sealed class ArchiveStockCommandValidator : AbstractValidator<ArchiveStockCommand>
{
    public ArchiveStockCommandValidator()
    {
        RuleFor(x => x.StockId).NotEmpty();
    }
}

internal sealed class ArchiveStockCommandHandler(
    IStockRepository stockRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveStockCommand>
{
    public async Task<Result> Handle(ArchiveStockCommand request, CancellationToken cancellationToken)
    {
        Stock? stock = await stockRepository.GetAsync(request.StockId, cancellationToken);
        if (stock is null)
        {
            return Result.Failure(StockErrors.NotFound(request.StockId));
        }

        Result archive = stock.Archive();
        if (archive.IsFailure)
        {
            return archive;
        }

        return await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);
    }
}
