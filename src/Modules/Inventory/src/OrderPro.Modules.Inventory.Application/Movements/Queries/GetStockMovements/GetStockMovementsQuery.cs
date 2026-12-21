using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;

public sealed record GetStockMovementsQuery(
    int Page,
    int PageSize,
    Guid? StockId,
    Guid? ProductId,
    Guid? WarehouseId,
    string? MovementType,
    DateTime? FromUtc,
    DateTime? ToUtc,
    string SearchTerm = "") : IQuery<PaginatedResult<StockMovementResponse>>;
