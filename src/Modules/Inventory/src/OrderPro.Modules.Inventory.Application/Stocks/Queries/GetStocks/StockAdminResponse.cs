using System.Text.Json.Serialization;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

public sealed record StockNamedRef(Guid Id, string Name);

public sealed record StockAdminResponse(
    Guid Id,
    Guid ProductId,
    Guid WarehouseId,
    decimal OnHand,
    decimal Reserved,
    decimal Quarantined,
    decimal Available,
    bool IsActive,
    string RowVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    StockNamedRef? Product = null);
