using System.Data.Common;
using Dapper;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Lots;

public sealed record InventoryLotResponse(
    Guid Id,
    Guid ProductId,
    Guid WarehouseId,
    string LotNumber,
    DateOnly? ManufacturedAt,
    DateOnly? ExpiresAt,
    decimal Quantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity,
    decimal UnitCost,
    string Status,
    string SupplierReference,
    string QuarantineReason,
    string RowVersion);

public sealed record GetLotsQuery(
    int Page,
    int PageSize,
    Guid? WarehouseId,
    Guid? ProductId,
    string? Status) : IQuery<PaginatedResult<InventoryLotResponse>>;

internal sealed class GetLotsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetLotsQuery, PaginatedResult<InventoryLotResponse>>
{
    public async Task<Result<PaginatedResult<InventoryLotResponse>>> Handle(
        GetLotsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [inventory].InventoryLots AS l
            WHERE (@WarehouseId IS NULL OR l.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR l.ProductId = @ProductId)
              AND (@Status IS NULL OR l.Status = @Status)
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, new
        {
            request.WarehouseId,
            request.ProductId,
            request.Status
        });

        string dataSql =
            $"""
            SELECT
                l.[Id], l.[ProductId], l.[WarehouseId], l.[LotNumber], l.[ManufacturedAt], l.[ExpiresAt],
                l.[Quantity], l.[ReservedQuantity],
                CASE WHEN l.[Quantity] - l.[ReservedQuantity] < 0 THEN CAST(0 AS decimal(12,2))
                     ELSE l.[Quantity] - l.[ReservedQuantity] END AS AvailableQuantity,
                l.[UnitCost], l.[Status], l.[SupplierReference], l.[QuarantineReason], l.[RowVersion]
            {baseSql}
            ORDER BY l.ExpiresAt, l.ReceivedAtUtc, l.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<LotRow> rows = (await connection.QueryAsync<LotRow>(dataSql, new
        {
            request.WarehouseId,
            request.ProductId,
            request.Status,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        })).AsList();

        var items = rows.Select(Map).ToList();
        return new PaginatedResult<InventoryLotResponse>(items, page, pageSize, totalCount);
    }

    internal static InventoryLotResponse Map(InventoryLot lot) =>
        new(
            lot.Id,
            lot.ProductId,
            lot.WarehouseId,
            lot.LotNumber,
            lot.ManufacturedAt,
            lot.ExpiresAt,
            lot.Quantity,
            lot.ReservedQuantity,
            lot.AvailableQuantity,
            lot.UnitCost,
            lot.Status.ToString(),
            lot.SupplierReference,
            lot.QuarantineReason,
            Convert.ToBase64String(lot.RowVersion ?? []));

    internal static InventoryLotResponse Map(LotRow row) =>
        new(
            row.Id,
            row.ProductId,
            row.WarehouseId,
            row.LotNumber,
            row.ManufacturedAt.HasValue ? DateOnly.FromDateTime(row.ManufacturedAt.Value) : null,
            row.ExpiresAt.HasValue ? DateOnly.FromDateTime(row.ExpiresAt.Value) : null,
            row.Quantity,
            row.ReservedQuantity,
            row.AvailableQuantity,
            row.UnitCost,
            row.Status,
            row.SupplierReference,
            row.QuarantineReason,
            Convert.ToBase64String(row.RowVersion));

    internal sealed class LotRow
    {
        public Guid Id { get; init; }
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
        public string LotNumber { get; init; } = string.Empty;
        public DateTime? ManufacturedAt { get; init; }
        public DateTime? ExpiresAt { get; init; }
        public decimal Quantity { get; init; }
        public decimal ReservedQuantity { get; init; }
        public decimal AvailableQuantity { get; init; }
        public decimal UnitCost { get; init; }
        public string Status { get; init; } = string.Empty;
        public string SupplierReference { get; init; } = string.Empty;
        public string QuarantineReason { get; init; } = string.Empty;
        public byte[] RowVersion { get; init; } = [];
    }
}

public sealed record GetLotQuery(Guid LotId) : IQuery<InventoryLotResponse>;

internal sealed class GetLotQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetLotQuery, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(GetLotQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                l.Id, l.ProductId, l.WarehouseId, l.LotNumber, l.ManufacturedAt, l.ExpiresAt,
                l.Quantity, l.ReservedQuantity,
                CASE WHEN l.Quantity - l.ReservedQuantity < 0 THEN CAST(0 AS decimal(12,2))
                     ELSE l.Quantity - l.ReservedQuantity END AS AvailableQuantity,
                l.UnitCost, l.Status, l.SupplierReference, l.QuarantineReason, l.RowVersion
            FROM [inventory].InventoryLots AS l
            WHERE l.Id = @LotId;
            """;

        GetLotsQueryHandler.LotRow? row =
            await connection.QuerySingleOrDefaultAsync<GetLotsQueryHandler.LotRow>(sql, new { request.LotId });

        return row is null
            ? Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(request.LotId))
            : GetLotsQueryHandler.Map(row);
    }
}

public sealed record CreateLotCommand(
    Guid ActorUserId,
    Guid ProductId,
    Guid WarehouseId,
    string LotNumber,
    DateOnly? ManufacturedAt,
    DateOnly? ExpiresAt,
    decimal OpeningQuantity,
    decimal UnitCost,
    string SupplierReference,
    string IdempotencyKey) : ICommand<InventoryLotResponse>;

internal sealed class CreateLotCommandValidator : AbstractValidator<CreateLotCommand>
{
    public CreateLotCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.LotNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.OpeningQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SupplierReference).MaximumLength(100);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class CreateLotCommandHandler(
    IWarehouseRepository warehouses,
    IInventoryLotRepository lots,
    IInventoryOperationRepository operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateLotCommand, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(CreateLotCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.ProductId,
            request.WarehouseId,
            request.LotNumber.Trim().ToUpperInvariant(),
            request.ManufacturedAt,
            request.ExpiresAt,
            request.OpeningQuantity,
            request.UnitCost,
            request.SupplierReference);

        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations,
            "create_lot",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<InventoryLotResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            InventoryLot? existing = await lots.GetAsync(replay.ResourceId, cancellationToken);
            return existing is null
                ? Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(replay.ResourceId))
                : GetLotsQueryHandler.Map(existing);
        }

        if (!await warehouses.IsActiveAsync(request.WarehouseId, cancellationToken))
        {
            return Result.Failure<InventoryLotResponse>(WarehouseErrors.NotFound(request.WarehouseId));
        }

        DateTime now = clock.UtcNow;
        Result<InventoryLot> create = InventoryLot.Create(
            request.ProductId,
            request.WarehouseId,
            request.LotNumber,
            request.ManufacturedAt,
            request.ExpiresAt,
            request.OpeningQuantity,
            request.UnitCost,
            request.SupplierReference,
            now);

        if (create.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(create.Error);
        }

        Result<InventoryOperation> claim = InventoryOperation.Create(
            "create_lot",
            request.IdempotencyKey,
            fingerprint,
            create.Value.Id,
            now);

        if (claim.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(claim.Error);
        }

        lots.Insert(create.Value);
        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<InventoryLotResponse>(save.Error)
            : GetLotsQueryHandler.Map(create.Value);
    }
}

public sealed record SetLotQualityCommand(
    Guid ActorUserId,
    Guid LotId,
    string Status,
    string Reason,
    string RowVersion,
    string IdempotencyKey) : ICommand<InventoryLotResponse>;

internal sealed class SetLotQualityCommandValidator : AbstractValidator<SetLotQualityCommand>
{
    public SetLotQualityCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.LotId).NotEmpty();
        RuleFor(x => x.Status).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(255);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class SetLotQualityCommandHandler(
    IInventoryLotRepository lots,
    IInventoryOperationRepository operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<SetLotQualityCommand, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(SetLotQualityCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Status, true, out InventoryLotStatus status))
        {
            return Result.Failure<InventoryLotResponse>(InventoryLotErrors.InvalidStatus);
        }

        string fingerprint = IdempotencyFingerprint.Compute(request.LotId, status.ToString(), request.Reason);
        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations,
            "lot_quality",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<InventoryLotResponse>(replay.Error);
        }

        InventoryLot? lot = await lots.GetAsync(request.LotId, cancellationToken);
        if (lot is null)
        {
            return Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(request.LotId));
        }

        if (replay.ShouldReplay)
        {
            return GetLotsQueryHandler.Map(lot);
        }

        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(version.Error);
        }

        lots.SetOriginalRowVersion(lot, version.Value);
        DateTime now = clock.UtcNow;
        Result quality = lot.SetQualityState(status, request.Reason, request.ActorUserId, now);
        if (quality.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(quality.Error);
        }

        Result<InventoryOperation> claim = InventoryOperation.Create(
            "lot_quality",
            request.IdempotencyKey,
            fingerprint,
            request.LotId,
            now);

        if (claim.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(claim.Error);
        }

        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<InventoryLotResponse>(save.Error)
            : GetLotsQueryHandler.Map(lot);
    }
}

public sealed record ReleaseReturnLotCommand(Guid ActorUserId, Guid LotId) : ICommand;

internal sealed class ReleaseReturnLotCommandValidator : AbstractValidator<ReleaseReturnLotCommand>
{
    public ReleaseReturnLotCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.LotId).NotEmpty();
    }
}

internal sealed class ReleaseReturnLotCommandHandler(
    IInventoryLotRepository lots,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReleaseReturnLotCommand>
{
    public async Task<Result> Handle(ReleaseReturnLotCommand request, CancellationToken cancellationToken)
    {
        InventoryLot? lot = await lots.GetAsync(request.LotId, cancellationToken);
        if (lot is null)
        {
            return Result.Failure(InventoryLotErrors.NotFound(request.LotId));
        }

        if (lot.Status != InventoryLotStatus.Quarantine)
        {
            return Result.Failure(InventoryLotErrors.NotQuarantined);
        }

        Result release = lot.SetQualityState(
            InventoryLotStatus.Active,
            "return inspection passed",
            request.ActorUserId,
            clock.UtcNow);

        if (release.IsFailure)
        {
            return release;
        }

        return await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);
    }
}
