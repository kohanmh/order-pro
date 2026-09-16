using System.Data.Common;
using Dapper;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

public sealed record CycleCountResponse(
    Guid Id,
    string CountNumber,
    Guid WarehouseId,
    string Status,
    DateTime CountedAtUtc,
    DateTime? PostedAtUtc,
    int LineCount,
    string RowVersion,
    bool Replayed);

public sealed record CycleCountLineResponse(
    Guid Id, Guid LotId, decimal CountedQuantity, decimal? SystemQuantity, decimal? VarianceQuantity, string Reason);

public sealed record CycleCountDetailResponse(CycleCountResponse Header, IReadOnlyList<CycleCountLineResponse> Lines);

public sealed record CycleCountLineRequest(Guid LotId, decimal CountedQuantity, string Reason);

public sealed record GetCycleCountsQuery(string? Status) : IQuery<IReadOnlyList<CycleCountResponse>>;

internal sealed class GetCycleCountsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCycleCountsQuery, IReadOnlyList<CycleCountResponse>>
{
    public async Task<Result<IReadOnlyList<CycleCountResponse>>> Handle(
        GetCycleCountsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (250)
                c.Id, c.CountNumber, c.WarehouseId, c.Status, c.CountedAtUtc, c.PostedAtUtc,
                (SELECT COUNT(*) FROM [inventory].CycleCountLines l WHERE l.CycleCountId = c.Id) AS LineCount,
                c.RowVersion
            FROM [inventory].CycleCounts AS c
            WHERE (@Status IS NULL OR c.Status = @Status)
            ORDER BY c.CountedAtUtc DESC;
            """;

        List<CountRow> rows = (await connection.QueryAsync<CountRow>(sql, new { request.Status })).AsList();
        return rows.Select(x => Map(x)).ToList();
    }

    internal static CycleCountResponse Map(CountRow row, bool replayed = false) =>
        new(row.Id, row.CountNumber, row.WarehouseId, row.Status, row.CountedAtUtc, row.PostedAtUtc, row.LineCount,
            Convert.ToBase64String(row.RowVersion), replayed);

    internal static CycleCountResponse Map(CycleCount count, int lineCount, bool replayed) =>
        new(count.Id, count.CountNumber, count.WarehouseId, count.Status.ToString(), count.CountedAtUtc,
            count.PostedAtUtc, lineCount, Convert.ToBase64String(count.RowVersion ?? []), replayed);

    internal sealed record CountRow(
        Guid Id, string CountNumber, Guid WarehouseId, string Status, DateTime CountedAtUtc,
        DateTime? PostedAtUtc, int LineCount, byte[] RowVersion);
}

public sealed record GetCycleCountQuery(Guid CycleCountId) : IQuery<CycleCountDetailResponse>;

internal sealed class GetCycleCountQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCycleCountQuery, CycleCountDetailResponse>
{
    public async Task<Result<CycleCountDetailResponse>> Handle(
        GetCycleCountQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        GetCycleCountsQueryHandler.CountRow? header =
            await connection.QuerySingleOrDefaultAsync<GetCycleCountsQueryHandler.CountRow>(
                """
                SELECT c.Id, c.CountNumber, c.WarehouseId, c.Status, c.CountedAtUtc, c.PostedAtUtc,
                       (SELECT COUNT(*) FROM [inventory].CycleCountLines l WHERE l.CycleCountId = c.Id) AS LineCount,
                       c.RowVersion
                FROM [inventory].CycleCounts AS c
                WHERE c.Id = @CycleCountId;
                """,
                new { request.CycleCountId });

        if (header is null)
        {
            return Result.Failure<CycleCountDetailResponse>(InventoryDocumentErrors.CycleCountNotFound(request.CycleCountId));
        }

        List<CycleCountLineResponse> lines = (await connection.QueryAsync<CycleCountLineResponse>(
            """
            SELECT l.Id, l.LotId, l.CountedQuantity, l.SystemQuantity, l.VarianceQuantity, l.Reason
            FROM [inventory].CycleCountLines AS l
            WHERE l.CycleCountId = @CycleCountId;
            """,
            new { request.CycleCountId })).AsList();

        return new CycleCountDetailResponse(GetCycleCountsQueryHandler.Map(header), lines);
    }
}

public sealed record CreateCycleCountCommand(
    Guid ActorUserId,
    string CountNumber,
    Guid WarehouseId,
    DateTime CountedAtUtc,
    IReadOnlyList<CycleCountLineRequest> Lines,
    string IdempotencyKey) : ICommand<CycleCountResponse>;

internal sealed class CreateCycleCountCommandValidator : AbstractValidator<CreateCycleCountCommand>
{
    public CreateCycleCountCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.CountNumber).NotEmpty().MaximumLength(60);
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class CreateCycleCountCommandHandler(
    IWarehouseRepository warehouses,
    ICycleCountRepository counts,
    IInventoryOperationRepository operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateCycleCountCommand, CycleCountResponse>
{
    public async Task<Result<CycleCountResponse>> Handle(
        CreateCycleCountCommand request,
        CancellationToken cancellationToken)
    {
        if (request.Lines.Count is 0 or > 1000)
        {
            return Result.Failure<CycleCountResponse>(InventoryDocumentErrors.InvalidLineCount);
        }

        string fingerprint = IdempotencyFingerprint.Compute(
            request.CountNumber, request.WarehouseId, request.CountedAtUtc,
            string.Join(';', request.Lines.Select(x => $"{x.LotId}:{x.CountedQuantity}")));

        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations, "create_count", request.IdempotencyKey, fingerprint, cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure<CycleCountResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            CycleCount? existing = await counts.GetWithLinesAsync(replay.ResourceId, cancellationToken);
            return existing is null
                ? Result.Failure<CycleCountResponse>(InventoryDocumentErrors.CycleCountNotFound(replay.ResourceId))
                : GetCycleCountsQueryHandler.Map(existing, existing.Lines.Count, true);
        }

        if (!await warehouses.IsActiveAsync(request.WarehouseId, cancellationToken))
        {
            return Result.Failure<CycleCountResponse>(WarehouseErrors.NotFound(request.WarehouseId));
        }

        Result<CycleCount> create = CycleCount.Create(
            request.CountNumber, request.WarehouseId, request.CountedAtUtc, request.ActorUserId);
        if (create.IsFailure)
        {
            return Result.Failure<CycleCountResponse>(create.Error);
        }

        counts.Insert(create.Value);
        foreach (CycleCountLineRequest line in request.Lines)
        {
            Result<CycleCountLine> created = CycleCountLine.Create(create.Value.Id, line.LotId, line.CountedQuantity);
            if (created.IsFailure)
            {
                return Result.Failure<CycleCountResponse>(created.Error);
            }

            counts.InsertLine(created.Value);
        }

        Result<InventoryOperation> claim = InventoryOperation.Create(
            "create_count", request.IdempotencyKey, fingerprint, create.Value.Id, clock.UtcNow);
        if (claim.IsFailure)
        {
            return Result.Failure<CycleCountResponse>(claim.Error);
        }

        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        return save.IsFailure
            ? Result.Failure<CycleCountResponse>(save.Error)
            : GetCycleCountsQueryHandler.Map(create.Value, request.Lines.Count, false);
    }
}

public sealed record PostCycleCountCommand(
    Guid CycleCountId, string RowVersion, string IdempotencyKey) : ICommand<CycleCountResponse>;

internal sealed class PostCycleCountCommandValidator : AbstractValidator<PostCycleCountCommand>
{
    public PostCycleCountCommandValidator()
    {
        RuleFor(x => x.CycleCountId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class PostCycleCountCommandHandler(
    ICycleCountRepository counts,
    IInventoryLotRepository lots,
    IStockRepository stocks,
    IStockMovementRepository movements,
    IInventoryOperationRepository operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<PostCycleCountCommand, CycleCountResponse>
{
    public Task<Result<CycleCountResponse>> Handle(
        PostCycleCountCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            string fingerprint = IdempotencyFingerprint.Compute(request.CycleCountId);
            IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
                operations, "post_count", request.IdempotencyKey, fingerprint, ct);
            if (replay.Error is not null)
            {
                return Result.Failure<CycleCountResponse>(replay.Error);
            }

            CycleCount? doc = await counts.GetWithLinesAsync(request.CycleCountId, ct);
            if (doc is null)
            {
                return Result.Failure<CycleCountResponse>(InventoryDocumentErrors.CycleCountNotFound(request.CycleCountId));
            }

            if (replay.ShouldReplay)
            {
                return GetCycleCountsQueryHandler.Map(doc, doc.Lines.Count, true);
            }

            Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<CycleCountResponse>(version.Error);
            }

            counts.SetOriginalRowVersion(doc, version.Value);
            DateTime now = clock.UtcNow;
            foreach (CycleCountLine line in doc.Lines)
            {
                InventoryLot? lot = await lots.GetAsync(line.LotId, ct);
                if (lot is null)
                {
                    return Result.Failure<CycleCountResponse>(InventoryLotErrors.NotFound(line.LotId));
                }

                if (lot.WarehouseId != doc.WarehouseId)
                {
                    return Result.Failure<CycleCountResponse>(InventoryDocumentErrors.CountLotWrongWarehouse);
                }

                decimal system = lot.Quantity;
                Result<decimal> variance = lot.Reconcile(line.CountedQuantity, now);
                if (variance.IsFailure)
                {
                    return Result.Failure<CycleCountResponse>(variance.Error);
                }

                Result postedLine = line.Post(system, string.Empty);
                if (postedLine.IsFailure)
                {
                    return Result.Failure<CycleCountResponse>(postedLine.Error);
                }

                Stock? stock = await stocks.GetByProductWarehouseAsync(lot.ProductId, doc.WarehouseId, ct);
                if (stock is null)
                {
                    return Result.Failure<CycleCountResponse>(StockErrors.StockNotFound);
                }

                if (variance.Value != 0)
                {
                    Result change = stock.ChangeOnHand(variance.Value, now);
                    if (change.IsFailure)
                    {
                        return Result.Failure<CycleCountResponse>(change.Error);
                    }

                    Result<StockMovement> movement = StockMovement.Create(
                        stock,
                        Math.Abs(variance.Value),
                        "cycle_count_adjustment",
                        "cycle-count:" + request.CycleCountId + ":" + line.Id,
                        request.CycleCountId,
                        now);

                    if (movement.IsFailure)
                    {
                        return Result.Failure<CycleCountResponse>(movement.Error);
                    }

                    movements.Insert(movement.Value);
                }
            }

            Result post = doc.Post(now);
            if (post.IsFailure)
            {
                return Result.Failure<CycleCountResponse>(post.Error);
            }

            Result<InventoryOperation> claim = InventoryOperation.Create(
                "post_count", request.IdempotencyKey, fingerprint, request.CycleCountId, now);
            if (claim.IsFailure)
            {
                return Result.Failure<CycleCountResponse>(claim.Error);
            }

            operations.Insert(claim.Value);
            return GetCycleCountsQueryHandler.Map(doc, doc.Lines.Count, false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
