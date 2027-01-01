using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.PostPurchaseReceipt;

internal sealed class PostPurchaseReceiptCommandHandler(
    IPurchaseReceiptCommandRepository receipts,
    IWarehouseCommandRepository warehouses,
    IInventoryLotCommandRepository lots,
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IBusinessIdempotency<InventoryWriteModule> operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<PostPurchaseReceiptCommand, PurchaseReceiptResponse>
{
    public Task<Result<PurchaseReceiptResponse>> Handle(
        PostPurchaseReceiptCommand request,
        CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> operation = InventoryOperations.PostPurchaseReceipt(request);
        if (operation.IsFailure)
        {
            return Task.FromResult(Result.Failure<PurchaseReceiptResponse>(operation.Error));
        }

        return unitOfWork.ExecuteSerializableAsync(
            ct => InventoryResourceReplay.ResolveAsync(operations, operation.Value, StageAsync, response => response.Id, ReplayAsync, ct),
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);

        async Task<Result<PurchaseReceiptResponse>> StageAsync(IIdempotencyReservationScope<InventoryWriteModule> scope, CancellationToken ct)
        {
            PurchaseReceipt? receipt = await receipts.GetWithLinesAsync(request.ReceiptId, ct);
            if (receipt is null)
            {
                return Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.ReceiptNotFound(request.ReceiptId));
            }

            Warehouse? warehouse = await warehouses.GetByIdAsync(receipt.WarehouseId, ct);
            if (warehouse is null || !warehouse.IsActive)
            {
                return Result.Failure<PurchaseReceiptResponse>(WarehouseErrors.NotFound(receipt.WarehouseId));
            }

            if (warehouse.VendorBranchId != receipt.VendorBranchId)
            {
                return Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.WarehouseVendorBranchMismatch);
            }

            if (warehouse.IsDistributorManaged)
            {
                return Result.Failure<PurchaseReceiptResponse>(StockErrors.DistributorManagedStock);
            }

            Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<PurchaseReceiptResponse>(version.Error);
            }

            receipts.SetOriginalRowVersion(receipt, version.Value);
            DateTime now = clock.UtcNow;
            foreach (PurchaseReceiptLine line in receipt.Lines)
            {
                InventoryLot? lot = await lots.GetByIdentityAsync(
                    receipt.WarehouseId,
                    line.ProductId,
                    line.LotNumber,
                    ct);

                if (lot is null)
                {
                    Result<InventoryLot> createdLot = InventoryLot.Create(
                        line.ProductId,
                        receipt.WarehouseId,
                        line.LotNumber,
                        line.ManufacturedAt,
                        line.ExpiresAt,
                        0,
                        line.UnitCost,
                        receipt.SupplierDocumentNumber,
                        now);

                    if (createdLot.IsFailure)
                    {
                        return Result.Failure<PurchaseReceiptResponse>(createdLot.Error);
                    }

                    lot = createdLot.Value;
                    lots.Add(lot);
                }

                Result receiveLot = lot.Receive(line.Quantity, now);
                if (receiveLot.IsFailure)
                {
                    return Result.Failure<PurchaseReceiptResponse>(receiveLot.Error);
                }

                Stock? stock = await stocks.GetByProductWarehouseAsync(line.ProductId, receipt.WarehouseId, ct);
                if (stock is null)
                {
                    Result<Stock> createdStock = Stock.Create(line.ProductId, receipt.WarehouseId, 0, 0, now);
                    if (createdStock.IsFailure)
                    {
                        return Result.Failure<PurchaseReceiptResponse>(createdStock.Error);
                    }

                    stock = createdStock.Value;
                    stocks.Add(stock);
                }

                Result change = stock.ChangeOnHand(line.Quantity, now);
                if (change.IsFailure)
                {
                    return Result.Failure<PurchaseReceiptResponse>(change.Error);
                }

                Result<StockMovement> movement = StockMovement.Create(
                    stock,
                    line.Quantity,
                    "receipt",
                    "purchase-receipt:" + request.ReceiptId + ":" + line.Id,
                    request.ReceiptId,
                    now);

                if (movement.IsFailure)
                {
                    return Result.Failure<PurchaseReceiptResponse>(movement.Error);
                }

                movements.Add(movement.Value);
            }

            Result post = receipt.Post(now);
            if (post.IsFailure)
            {
                return Result.Failure<PurchaseReceiptResponse>(post.Error);
            }

            scope.SetCompletionTime(now);

            return PurchaseReceiptMapping.Map(receipt, receipt.Lines.Count, false);
        }

        async Task<Result<PurchaseReceiptResponse>> ReplayAsync(Guid _, CancellationToken ct)
        {
            PurchaseReceipt? receipt = await receipts.GetWithLinesAsync(request.ReceiptId, ct);
            return receipt is null
                ? Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.ReceiptNotFound(request.ReceiptId))
                : Result.Success(PurchaseReceiptMapping.Map(receipt, receipt.Lines.Count, true));
        }
    }
}
