using System.Data.Common;
using Dapper;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Transfers;

public sealed record StockTransferNamedRef(Guid Id, string Name);

public sealed record StockTransferResponse(
    Guid Id,
    string TransferNumber,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    string Status,
    DateTime? DispatchedAtUtc,
    DateTime? ReceivedAtUtc,
    int LineCount,
    string RowVersion,
    bool Replayed,
    StockTransferNamedRef? SourceWarehouse = null,
    StockTransferNamedRef? DestinationWarehouse = null);

public sealed record StockTransferLineResponse(
    Guid Id,
    Guid ProductId,
    Guid? LotId,
    decimal Quantity,
    StockTransferNamedRef? Product = null);

public sealed record StockTransferDetailResponse(
    StockTransferResponse Header,
    IReadOnlyList<StockTransferLineResponse> Lines);

public sealed record StockTransferLineRequest(Guid ProductId, Guid? LotId, decimal Quantity);

public sealed record GetStockTransfersQuery(
    int Page,
    int PageSize,
    string? Status,
    Guid? WarehouseId) : IQuery<PaginatedResult<StockTransferResponse>>;

internal sealed class GetStockTransfersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStockTransfersQuery, PaginatedResult<StockTransferResponse>>
{
    public async Task<Result<PaginatedResult<StockTransferResponse>>> Handle(
        GetStockTransfersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, "");
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var filter = new { request.Status, request.WarehouseId };
        const string fromSql =
            """
            FROM [inventory].StockTransfers AS t
            INNER JOIN [inventory].Warehouses AS src ON src.Id = t.SourceWarehouseId
            INNER JOIN [inventory].Warehouses AS dest ON dest.Id = t.DestinationWarehouseId
            WHERE (@Status IS NULL OR t.Status = @Status)
              AND (@WarehouseId IS NULL
                   OR t.SourceWarehouseId = @WarehouseId
                   OR t.DestinationWarehouseId = @WarehouseId)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {fromSql}", filter, cancellationToken: cancellationToken));
        List<TransferRow> rows = (await connection.QueryAsync<TransferRow>(new CommandDefinition(
            $"""
            SELECT
                t.Id, t.TransferNumber, t.SourceWarehouseId, t.DestinationWarehouseId, t.Status,
                t.DispatchedAtUtc, t.ReceivedAtUtc,
                (SELECT COUNT(*) FROM [inventory].StockTransferLines l WHERE l.TransferId = t.Id) AS LineCount,
                t.RowVersion,
                src.Name AS SourceWarehouseName,
                dest.Name AS DestinationWarehouseName
            {fromSql}
            ORDER BY t.CreatedAtUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            new { request.Status, request.WarehouseId, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<StockTransferResponse>([.. rows.Select(x => Map(x))], page, pageSize, totalCount);
    }

    internal static StockTransferResponse Map(TransferRow row, bool replayed = false) =>
        new(row.Id, row.TransferNumber, row.SourceWarehouseId, row.DestinationWarehouseId, row.Status,
            row.DispatchedAtUtc, row.ReceivedAtUtc, row.LineCount, Convert.ToBase64String(row.RowVersion), replayed,
            new StockTransferNamedRef(row.SourceWarehouseId, row.SourceWarehouseName ?? string.Empty),
            new StockTransferNamedRef(row.DestinationWarehouseId, row.DestinationWarehouseName ?? string.Empty));

    internal static StockTransferResponse Map(StockTransfer transfer, int lineCount, bool replayed) =>
        new(transfer.Id, transfer.TransferNumber, transfer.SourceWarehouseId, transfer.DestinationWarehouseId,
            transfer.Status.ToString(), transfer.DispatchedAtUtc, transfer.ReceivedAtUtc, lineCount,
            Convert.ToBase64String(transfer.RowVersion ?? []), replayed);

    internal sealed record TransferRow(
        Guid Id, string TransferNumber, Guid SourceWarehouseId, Guid DestinationWarehouseId, string Status,
        DateTime? DispatchedAtUtc, DateTime? ReceivedAtUtc, int LineCount, byte[] RowVersion,
        string? SourceWarehouseName = null, string? DestinationWarehouseName = null);
}

public sealed record GetStockTransferQuery(Guid TransferId) : IQuery<StockTransferDetailResponse>;

internal sealed class GetStockTransferQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
    : IQueryHandler<GetStockTransferQuery, StockTransferDetailResponse>
{
    public async Task<Result<StockTransferDetailResponse>> Handle(
        GetStockTransferQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string headerSql =
            """
            SELECT t.Id, t.TransferNumber, t.SourceWarehouseId, t.DestinationWarehouseId, t.Status,
                   t.DispatchedAtUtc, t.ReceivedAtUtc,
                   (SELECT COUNT(*) FROM [inventory].StockTransferLines l WHERE l.TransferId = t.Id) AS LineCount,
                   t.RowVersion,
                   src.Name AS SourceWarehouseName,
                   dest.Name AS DestinationWarehouseName
            FROM [inventory].StockTransfers AS t
            INNER JOIN [inventory].Warehouses AS src ON src.Id = t.SourceWarehouseId
            INNER JOIN [inventory].Warehouses AS dest ON dest.Id = t.DestinationWarehouseId
            WHERE t.Id = @TransferId;
            """;

        GetStockTransfersQueryHandler.TransferRow? header =
            await connection.QuerySingleOrDefaultAsync<GetStockTransfersQueryHandler.TransferRow>(new CommandDefinition(
                headerSql, new { request.TransferId }, cancellationToken: cancellationToken));
        if (header is null)
        {
            return Result.Failure<StockTransferDetailResponse>(InventoryDocumentErrors.TransferNotFound(request.TransferId));
        }

        List<TransferLineRow> lineRows = (await connection.QueryAsync<TransferLineRow>(new CommandDefinition(
            """
            SELECT l.Id, l.ProductId, l.LotId, l.Quantity
            FROM [inventory].StockTransferLines AS l
            WHERE l.TransferId = @TransferId;
            """,
            new { request.TransferId }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, ProductLookupDto> products =
            await GetStocksQueryHandler.LoadProductsAsync(
                catalog,
                lineRows.Select(row => row.ProductId),
                cancellationToken);

        List<StockTransferLineResponse> lines =
        [
            .. lineRows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out ProductLookupDto? product);
                return new StockTransferLineResponse(
                    row.Id,
                    row.ProductId,
                    row.LotId,
                    row.Quantity,
                    new StockTransferNamedRef(row.ProductId, product?.Name ?? string.Empty));
            })
        ];

        return new StockTransferDetailResponse(GetStockTransfersQueryHandler.Map(header), lines);
    }

    private sealed record TransferLineRow(Guid Id, Guid ProductId, Guid? LotId, decimal Quantity);
}

public sealed record CreateStockTransferCommand(
    Guid ActorUserId,
    string TransferNumber,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    IReadOnlyList<StockTransferLineRequest> Lines,
    string IdempotencyKey) : ICommand<StockTransferResponse>;

internal sealed class CreateStockTransferCommandValidator : AbstractValidator<CreateStockTransferCommand>
{
    public CreateStockTransferCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.TransferNumber).NotEmpty().MaximumLength(60);
        RuleFor(x => x.SourceWarehouseId).NotEmpty();
        RuleFor(x => x.DestinationWarehouseId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class CreateStockTransferCommandHandler(
    IWarehouseRepository warehouses,
    IInventoryLotRepository lots,
    IStockTransferRepository transfers,
    IInventoryOperationRepository operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateStockTransferCommand, StockTransferResponse>
{
    public async Task<Result<StockTransferResponse>> Handle(
        CreateStockTransferCommand request,
        CancellationToken cancellationToken)
    {
        if (request.Lines.Count is 0 or > 500)
        {
            return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.InvalidLineCount);
        }

        string fingerprint = IdempotencyFingerprint.Canonical(
            request.TransferNumber,
            request.SourceWarehouseId,
            request.DestinationWarehouseId,
            string.Join(
                ';',
                request.Lines
                    .OrderBy(x => x.ProductId)
                    .ThenBy(x => x.LotId)
                    .Select(x => $"{x.ProductId:N}:{x.LotId:N}:{x.Quantity}")));

        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations, "create_transfer", request.IdempotencyKey, fingerprint, cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure<StockTransferResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            StockTransfer? existing = await transfers.GetWithLinesAsync(replay.ResourceId, cancellationToken);
            return existing is null
                ? Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferNotFound(replay.ResourceId))
                : GetStockTransfersQueryHandler.Map(existing, existing.Lines.Count, true);
        }

        if (!await warehouses.IsActiveAsync(request.SourceWarehouseId, cancellationToken)
            || !await warehouses.IsActiveAsync(request.DestinationWarehouseId, cancellationToken))
        {
            return Result.Failure<StockTransferResponse>(WarehouseErrors.NotFound(request.SourceWarehouseId));
        }

        DateTime now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now);
        foreach (StockTransferLineRequest line in request.Lines)
        {
            if (!line.LotId.HasValue)
            {
                continue;
            }

            InventoryLot? lot = await lots.GetAsync(line.LotId.Value, cancellationToken);
            if (lot is null)
            {
                return Result.Failure<StockTransferResponse>(InventoryLotErrors.NotFound(line.LotId.Value));
            }

            if (lot.ProductId != line.ProductId)
            {
                return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferLotProductMismatch);
            }

            if (lot.WarehouseId != request.SourceWarehouseId || !lot.IsSellable(today))
            {
                return Result.Failure<StockTransferResponse>(
                    lot.WarehouseId != request.SourceWarehouseId
                        ? InventoryDocumentErrors.TransferLotWrongWarehouse
                        : InventoryDocumentErrors.TransferLotNotSellable);
            }
        }

        Result<StockTransfer> create = StockTransfer.Create(
            request.TransferNumber,
            request.SourceWarehouseId,
            request.DestinationWarehouseId,
            request.ActorUserId,
            now);

        if (create.IsFailure)
        {
            return Result.Failure<StockTransferResponse>(create.Error);
        }

        foreach (StockTransferLineRequest line in request.Lines)
        {
            Result added = create.Value.AddLine(line.ProductId, line.LotId, line.Quantity);
            if (added.IsFailure)
            {
                return Result.Failure<StockTransferResponse>(added.Error);
            }
        }

        transfers.Insert(create.Value);

        Result<InventoryOperation> claim = InventoryOperation.Create(
            "create_transfer", request.IdempotencyKey, fingerprint, create.Value.Id, now);
        if (claim.IsFailure)
        {
            return Result.Failure<StockTransferResponse>(claim.Error);
        }

        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        return save.IsFailure
            ? Result.Failure<StockTransferResponse>(save.Error)
            : GetStockTransfersQueryHandler.Map(create.Value, request.Lines.Count, false);
    }
}

public sealed record DispatchStockTransferCommand(
    Guid TransferId, string RowVersion, string IdempotencyKey) : ICommand<StockTransferResponse>;

public sealed record ReceiveStockTransferCommand(
    Guid TransferId, string RowVersion, string IdempotencyKey) : ICommand<StockTransferResponse>;

internal sealed class DispatchStockTransferCommandValidator : AbstractValidator<DispatchStockTransferCommand>
{
    public DispatchStockTransferCommandValidator()
    {
        RuleFor(x => x.TransferId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class ReceiveStockTransferCommandValidator : AbstractValidator<ReceiveStockTransferCommand>
{
    public ReceiveStockTransferCommandValidator()
    {
        RuleFor(x => x.TransferId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class DispatchStockTransferCommandHandler(StockTransferWorkflow workflow)
    : ICommandHandler<DispatchStockTransferCommand, StockTransferResponse>
{
    public Task<Result<StockTransferResponse>> Handle(
        DispatchStockTransferCommand request,
        CancellationToken cancellationToken) =>
        workflow.TransitionAsync(request.TransferId, request.RowVersion, request.IdempotencyKey, true, cancellationToken);
}

internal sealed class ReceiveStockTransferCommandHandler(StockTransferWorkflow workflow)
    : ICommandHandler<ReceiveStockTransferCommand, StockTransferResponse>
{
    public Task<Result<StockTransferResponse>> Handle(
        ReceiveStockTransferCommand request,
        CancellationToken cancellationToken) =>
        workflow.TransitionAsync(request.TransferId, request.RowVersion, request.IdempotencyKey, false, cancellationToken);
}

public sealed class StockTransferWorkflow(
    IStockTransferRepository transfers,
    IInventoryLotRepository lots,
    IStockRepository stocks,
    IStockMovementRepository movements,
    IInventoryOperationRepository operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
{
    public Task<Result<StockTransferResponse>> TransitionAsync(
        Guid id,
        string rowVersion,
        string idempotencyKey,
        bool dispatch,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            string operation = dispatch ? "dispatch_transfer" : "receive_transfer";
            string fingerprint = IdempotencyFingerprint.Compute(id);
            IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
                operations, operation, idempotencyKey, fingerprint, ct);
            if (replay.Error is not null)
            {
                return Result.Failure<StockTransferResponse>(replay.Error);
            }

            StockTransfer? doc = await transfers.GetWithLinesAsync(id, ct);
            if (doc is null)
            {
                return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferNotFound(id));
            }

            if (replay.ShouldReplay)
            {
                return GetStockTransfersQueryHandler.Map(doc, doc.Lines.Count, true);
            }

            Result<byte[]> version = RowVersionParser.Parse(rowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<StockTransferResponse>(version.Error);
            }

            transfers.SetOriginalRowVersion(doc, version.Value);
            DateTime now = clock.UtcNow;
            foreach (StockTransferLine line in doc.Lines)
            {
                Guid warehouseId = dispatch ? doc.SourceWarehouseId : doc.DestinationWarehouseId;
                decimal delta = dispatch ? -line.Quantity : line.Quantity;
                Stock? stock = await stocks.GetByProductWarehouseAsync(line.ProductId, warehouseId, ct);
                if (stock is null && dispatch)
                {
                    return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.SourceStockNotFound);
                }

                if (stock is null)
                {
                    Result<Stock> created = Stock.Create(line.ProductId, warehouseId, 0, 0, now);
                    if (created.IsFailure)
                    {
                        return Result.Failure<StockTransferResponse>(created.Error);
                    }

                    stock = created.Value;
                    stocks.Insert(stock);
                }

                Result change = stock.ChangeOnHand(delta, now);
                if (change.IsFailure)
                {
                    return Result.Failure<StockTransferResponse>(change.Error);
                }

                Result<StockMovement> movement = StockMovement.Create(
                    stock,
                    line.Quantity,
                    dispatch ? "transfer_out" : "transfer_in",
                    operation + ":" + id + ":" + line.Id,
                    id,
                    now);

                if (movement.IsFailure)
                {
                    return Result.Failure<StockTransferResponse>(movement.Error);
                }

                movements.Insert(movement.Value);

                if (line.LotId.HasValue)
                {
                    InventoryLot? sourceLot = await lots.GetAsync(line.LotId.Value, ct);
                    if (sourceLot is null)
                    {
                        return Result.Failure<StockTransferResponse>(InventoryLotErrors.NotFound(line.LotId.Value));
                    }

                    if (dispatch)
                    {
                        if (sourceLot.WarehouseId != doc.SourceWarehouseId)
                        {
                            return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferLotWrongWarehouse);
                        }

                        if (sourceLot.ProductId != line.ProductId)
                        {
                            return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferLotProductMismatch);
                        }

                        if (!sourceLot.IsSellable(DateOnly.FromDateTime(now)))
                        {
                            return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferLotNotSellable);
                        }

                        Result dispatched = sourceLot.Dispatch(line.Quantity, now);
                        if (dispatched.IsFailure)
                        {
                            return Result.Failure<StockTransferResponse>(dispatched.Error);
                        }
                    }
                    else
                    {
                        InventoryLot? destinationLot = await lots.GetByIdentityAsync(
                            doc.DestinationWarehouseId, sourceLot.ProductId, sourceLot.LotNumber, ct);
                        if (destinationLot is null)
                        {
                            Result<InventoryLot> createdLot = InventoryLot.Create(
                                sourceLot.ProductId,
                                doc.DestinationWarehouseId,
                                sourceLot.LotNumber,
                                sourceLot.ManufacturedAt,
                                sourceLot.ExpiresAt,
                                0,
                                sourceLot.UnitCost,
                                sourceLot.SupplierReference,
                                now);

                            if (createdLot.IsFailure)
                            {
                                return Result.Failure<StockTransferResponse>(createdLot.Error);
                            }

                            destinationLot = createdLot.Value;
                            lots.Insert(destinationLot);
                        }

                        Result received = destinationLot.Receive(line.Quantity, now);
                        if (received.IsFailure)
                        {
                            return Result.Failure<StockTransferResponse>(received.Error);
                        }
                    }
                }
            }

            Result state = dispatch ? doc.Dispatch(now) : doc.Receive(now);
            if (state.IsFailure)
            {
                return Result.Failure<StockTransferResponse>(state.Error);
            }

            Result<InventoryOperation> claim = InventoryOperation.Create(
                operation, idempotencyKey, fingerprint, id, now);
            if (claim.IsFailure)
            {
                return Result.Failure<StockTransferResponse>(claim.Error);
            }

            operations.Insert(claim.Value);
            return GetStockTransfersQueryHandler.Map(doc, doc.Lines.Count, false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
