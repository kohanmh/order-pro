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
using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts;

public sealed record PurchaseReceiptNamedRef(Guid Id, string Name);

public sealed record PurchaseReceiptResponse(
    Guid Id,
    string ReceiptNumber,
    Guid WarehouseId,
    Guid VendorBranchId,
    string Status,
    DateTime ReceivedAtUtc,
    DateTime? PostedAtUtc,
    int LineCount,
    string RowVersion,
    bool Replayed,
    PurchaseReceiptNamedRef? Warehouse = null,
    PurchaseReceiptNamedRef? VendorBranch = null);

public sealed record PurchaseReceiptLineResponse(
    Guid Id,
    Guid ProductId,
    decimal Quantity,
    string LotNumber,
    DateOnly? ManufacturedAt,
    DateOnly? ExpiresAt,
    decimal UnitCost,
    PurchaseReceiptNamedRef? Product = null);

public sealed record PurchaseReceiptDetailResponse(
    PurchaseReceiptResponse Header,
    IReadOnlyList<PurchaseReceiptLineResponse> Lines);

public sealed record PurchaseReceiptLineRequest(
    Guid ProductId,
    decimal Quantity,
    string LotNumber,
    DateOnly? ManufacturedAt,
    DateOnly? ExpiresAt,
    decimal UnitCost);

public sealed record GetPurchaseReceiptsQuery(
    int Page,
    int PageSize,
    string? Status,
    Guid? WarehouseId) : IQuery<PaginatedResult<PurchaseReceiptResponse>>;

internal sealed class GetPurchaseReceiptsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IVendorBranchLookupClient vendorBranches)
    : IQueryHandler<GetPurchaseReceiptsQuery, PaginatedResult<PurchaseReceiptResponse>>
{
    public async Task<Result<PaginatedResult<PurchaseReceiptResponse>>> Handle(
        GetPurchaseReceiptsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, "");
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var filter = new { request.Status, request.WarehouseId };
        const string fromSql =
            """
            FROM [inventory].PurchaseReceipts AS r
            INNER JOIN [inventory].Warehouses AS w ON w.Id = r.WarehouseId
            WHERE (@Status IS NULL OR r.Status = @Status)
              AND (@WarehouseId IS NULL OR r.WarehouseId = @WarehouseId)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {fromSql}", filter, cancellationToken: cancellationToken));
        List<ReceiptRow> rows = (await connection.QueryAsync<ReceiptRow>(new CommandDefinition(
            $"""
            SELECT
                r.Id, r.ReceiptNumber, r.WarehouseId, r.VendorBranchId, r.Status, r.ReceivedAtUtc,
                r.PostedAtUtc,
                (SELECT COUNT(*) FROM [inventory].PurchaseReceiptLines l WHERE l.ReceiptId = r.Id) AS LineCount,
                r.RowVersion,
                w.Name AS WarehouseName
            {fromSql}
            ORDER BY r.CreatedAtUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            new { request.Status, request.WarehouseId, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> branchNames = await vendorBranches.GetNamesAsync(
            [.. rows.Select(row => row.VendorBranchId).Where(id => id != Guid.Empty).Distinct()],
            cancellationToken);

        return new PaginatedResult<PurchaseReceiptResponse>(
            [.. rows.Select(row => Map(row, replayed: false, branchNames))],
            page,
            pageSize,
            totalCount);
    }

    internal static PurchaseReceiptResponse Map(
        ReceiptRow row,
        bool replayed = false,
        IReadOnlyDictionary<Guid, string>? vendorBranchNames = null)
    {
        string branchName = "";
        if (vendorBranchNames is not null &&
            vendorBranchNames.TryGetValue(row.VendorBranchId, out string? found) &&
            !string.IsNullOrWhiteSpace(found))
        {
            branchName = found;
        }
        return new(
            row.Id,
            row.ReceiptNumber,
            row.WarehouseId,
            row.VendorBranchId,
            row.Status,
            row.ReceivedAtUtc,
            row.PostedAtUtc,
            row.LineCount,
            Convert.ToBase64String(row.RowVersion),
            replayed,
            new PurchaseReceiptNamedRef(row.WarehouseId, row.WarehouseName ?? string.Empty),
            new PurchaseReceiptNamedRef(row.VendorBranchId, branchName));
    }

    internal static PurchaseReceiptResponse Map(PurchaseReceipt receipt, int lineCount, bool replayed) =>
        new(
            receipt.Id,
            receipt.ReceiptNumber,
            receipt.WarehouseId,
            receipt.VendorBranchId,
            receipt.Status.ToString(),
            receipt.ReceivedAtUtc,
            receipt.PostedAtUtc,
            lineCount,
            Convert.ToBase64String(receipt.RowVersion ?? []),
            replayed);

    internal sealed record ReceiptRow(
        Guid Id,
        string ReceiptNumber,
        Guid WarehouseId,
        Guid VendorBranchId,
        string Status,
        DateTime ReceivedAtUtc,
        DateTime? PostedAtUtc,
        int LineCount,
        byte[] RowVersion,
        string? WarehouseName = null);
}

public sealed record GetPurchaseReceiptQuery(Guid ReceiptId) : IQuery<PurchaseReceiptDetailResponse>;

internal sealed class GetPurchaseReceiptQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog,
    IVendorBranchLookupClient vendorBranches)
    : IQueryHandler<GetPurchaseReceiptQuery, PurchaseReceiptDetailResponse>
{
    public async Task<Result<PurchaseReceiptDetailResponse>> Handle(
        GetPurchaseReceiptQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string headerSql =
            """
            SELECT
                r.Id, r.ReceiptNumber, r.WarehouseId, r.VendorBranchId, r.Status, r.ReceivedAtUtc,
                r.PostedAtUtc,
                (SELECT COUNT(*) FROM [inventory].PurchaseReceiptLines l WHERE l.ReceiptId = r.Id) AS LineCount,
                r.RowVersion,
                w.Name AS WarehouseName
            FROM [inventory].PurchaseReceipts AS r
            INNER JOIN [inventory].Warehouses AS w ON w.Id = r.WarehouseId
            WHERE r.Id = @ReceiptId;
            """;

        GetPurchaseReceiptsQueryHandler.ReceiptRow? header =
            await connection.QuerySingleOrDefaultAsync<GetPurchaseReceiptsQueryHandler.ReceiptRow>(new CommandDefinition(
                headerSql,
                new { request.ReceiptId }, cancellationToken: cancellationToken));

        if (header is null)
        {
            return Result.Failure<PurchaseReceiptDetailResponse>(InventoryDocumentErrors.ReceiptNotFound(request.ReceiptId));
        }

        const string lineSql =
            """
            SELECT l.Id, l.ProductId, l.Quantity, l.LotNumber, l.ManufacturedAt, l.ExpiresAt, l.UnitCost
            FROM [inventory].PurchaseReceiptLines AS l
            WHERE l.ReceiptId = @ReceiptId;
            """;

        // SQL `date` maps to DateTime with Dapper; DateOnly on the response DTO throws.
        List<LineRow> lineRows = (await connection.QueryAsync<LineRow>(new CommandDefinition(lineSql, new { request.ReceiptId }, cancellationToken: cancellationToken))).AsList();
        IReadOnlyDictionary<Guid, ProductLookupDto> products =
            await GetStocksQueryHandler.LoadProductsAsync(
                catalog,
                lineRows.Select(row => row.ProductId),
                cancellationToken);
        IReadOnlyDictionary<Guid, string> branchNames = await vendorBranches.GetNamesAsync(
            [header.VendorBranchId],
            cancellationToken);

        List<PurchaseReceiptLineResponse> lines =
        [
            .. lineRows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out ProductLookupDto? product);
                return new PurchaseReceiptLineResponse(
                    row.Id,
                    row.ProductId,
                    row.Quantity,
                    row.LotNumber,
                    row.ManufacturedAt.HasValue ? DateOnly.FromDateTime(row.ManufacturedAt.Value) : null,
                    row.ExpiresAt.HasValue ? DateOnly.FromDateTime(row.ExpiresAt.Value) : null,
                    row.UnitCost,
                    new PurchaseReceiptNamedRef(row.ProductId, product?.Name ?? string.Empty));
            }),
        ];

        return new PurchaseReceiptDetailResponse(
            GetPurchaseReceiptsQueryHandler.Map(header, replayed: false, branchNames),
            lines);
    }

    private sealed record LineRow(
        Guid Id,
        Guid ProductId,
        decimal Quantity,
        string LotNumber,
        DateTime? ManufacturedAt,
        DateTime? ExpiresAt,
        decimal UnitCost);
}

public sealed record CreatePurchaseReceiptCommand(
    Guid ActorUserId,
    string ReceiptNumber,
    Guid WarehouseId,
    Guid VendorBranchId,
    string SupplierDocumentNumber,
    DateTime ReceivedAtUtc,
    IReadOnlyList<PurchaseReceiptLineRequest> Lines,
    string IdempotencyKey) : ICommand<PurchaseReceiptResponse>;

internal sealed class CreatePurchaseReceiptCommandValidator : AbstractValidator<CreatePurchaseReceiptCommand>
{
    public CreatePurchaseReceiptCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.ReceiptNumber).NotEmpty().MaximumLength(60);
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.VendorBranchId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class CreatePurchaseReceiptCommandHandler(
    IWarehouseRepository warehouses,
    IPurchaseReceiptRepository receipts,
    IInventoryOperationRepository operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreatePurchaseReceiptCommand, PurchaseReceiptResponse>
{
    public async Task<Result<PurchaseReceiptResponse>> Handle(
        CreatePurchaseReceiptCommand request,
        CancellationToken cancellationToken)
    {
        if (request.Lines.Count is 0 or > 500)
        {
            return Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.InvalidLineCount);
        }

        string fingerprint = IdempotencyFingerprint.Canonical(
            request.ReceiptNumber,
            request.WarehouseId,
            request.VendorBranchId,
            request.SupplierDocumentNumber,
            request.ReceivedAtUtc,
            string.Join(
                ';',
                request.Lines
                    .OrderBy(x => x.ProductId)
                    .ThenBy(x => x.LotNumber, StringComparer.Ordinal)
                    .Select(x =>
                        $"{x.ProductId:N}:{x.LotNumber}:{x.Quantity}:{x.ManufacturedAt}:{x.ExpiresAt}:{x.UnitCost}")));

        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations, "create_receipt", request.IdempotencyKey, fingerprint, cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure<PurchaseReceiptResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            PurchaseReceipt? existing = await receipts.GetWithLinesAsync(replay.ResourceId, cancellationToken);
            return existing is null
                ? Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.ReceiptNotFound(replay.ResourceId))
                : GetPurchaseReceiptsQueryHandler.Map(existing, existing.Lines.Count, true);
        }

        Warehouse? warehouse = await warehouses.GetAsync(request.WarehouseId, cancellationToken);
        if (warehouse is null || !warehouse.IsActive)
        {
            return Result.Failure<PurchaseReceiptResponse>(WarehouseErrors.NotFound(request.WarehouseId));
        }

        if (warehouse.VendorBranchId != request.VendorBranchId)
        {
            return Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.WarehouseVendorBranchMismatch);
        }

        Result<PurchaseReceipt> create = PurchaseReceipt.Create(
            request.ReceiptNumber,
            request.WarehouseId,
            request.VendorBranchId,
            request.SupplierDocumentNumber,
            request.ReceivedAtUtc,
            request.ActorUserId);

        if (create.IsFailure)
        {
            return Result.Failure<PurchaseReceiptResponse>(create.Error);
        }

        receipts.Insert(create.Value);
        foreach (PurchaseReceiptLineRequest line in request.Lines)
        {
            Result<PurchaseReceiptLine> createdLine = PurchaseReceiptLine.Create(
                create.Value.Id,
                line.ProductId,
                line.Quantity,
                line.LotNumber,
                line.ManufacturedAt,
                line.ExpiresAt,
                line.UnitCost);

            if (createdLine.IsFailure)
            {
                return Result.Failure<PurchaseReceiptResponse>(createdLine.Error);
            }

            receipts.InsertLine(createdLine.Value);
        }

        DateTime now = clock.UtcNow;
        Result<InventoryOperation> claim = InventoryOperation.Create(
            "create_receipt",
            request.IdempotencyKey,
            fingerprint,
            create.Value.Id,
            now);

        if (claim.IsFailure)
        {
            return Result.Failure<PurchaseReceiptResponse>(claim.Error);
        }

        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<PurchaseReceiptResponse>(save.Error)
            : GetPurchaseReceiptsQueryHandler.Map(create.Value, request.Lines.Count, false);
    }
}

public sealed record PostPurchaseReceiptCommand(
    Guid ActorUserId,
    Guid ReceiptId,
    string RowVersion,
    string IdempotencyKey) : ICommand<PurchaseReceiptResponse>;

internal sealed class PostPurchaseReceiptCommandValidator : AbstractValidator<PostPurchaseReceiptCommand>
{
    public PostPurchaseReceiptCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.ReceiptId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class PostPurchaseReceiptCommandHandler(
    IPurchaseReceiptRepository receipts,
    IWarehouseRepository warehouses,
    IInventoryLotRepository lots,
    IStockRepository stocks,
    IStockMovementRepository movements,
    IInventoryOperationRepository operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<PostPurchaseReceiptCommand, PurchaseReceiptResponse>
{
    public Task<Result<PurchaseReceiptResponse>> Handle(
        PostPurchaseReceiptCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            string fingerprint = IdempotencyFingerprint.Compute(request.ReceiptId);
            IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
                operations, "post_receipt", request.IdempotencyKey, fingerprint, ct);
            if (replay.Error is not null)
            {
                return Result.Failure<PurchaseReceiptResponse>(replay.Error);
            }

            PurchaseReceipt? receipt = await receipts.GetWithLinesAsync(request.ReceiptId, ct);
            if (receipt is null)
            {
                return Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.ReceiptNotFound(request.ReceiptId));
            }

            if (replay.ShouldReplay)
            {
                return GetPurchaseReceiptsQueryHandler.Map(receipt, receipt.Lines.Count, true);
            }

            Warehouse? warehouse = await warehouses.GetAsync(receipt.WarehouseId, ct);
            if (warehouse is null || !warehouse.IsActive)
            {
                return Result.Failure<PurchaseReceiptResponse>(WarehouseErrors.NotFound(receipt.WarehouseId));
            }

            if (warehouse.VendorBranchId != receipt.VendorBranchId)
            {
                return Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.WarehouseVendorBranchMismatch);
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
                    lots.Insert(lot);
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
                    stocks.Insert(stock);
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

                movements.Insert(movement.Value);
            }

            Result post = receipt.Post(now);
            if (post.IsFailure)
            {
                return Result.Failure<PurchaseReceiptResponse>(post.Error);
            }

            Result<InventoryOperation> claim = InventoryOperation.Create(
                "post_receipt",
                request.IdempotencyKey,
                fingerprint,
                request.ReceiptId,
                now);

            if (claim.IsFailure)
            {
                return Result.Failure<PurchaseReceiptResponse>(claim.Error);
            }

            operations.Insert(claim.Value);
            return GetPurchaseReceiptsQueryHandler.Map(receipt, receipt.Lines.Count, false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
