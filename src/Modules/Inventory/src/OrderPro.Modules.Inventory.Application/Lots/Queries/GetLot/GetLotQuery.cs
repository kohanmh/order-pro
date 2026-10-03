using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLot;

public sealed record GetLotQuery(Guid LotId) : IQuery<InventoryLotResponse>;
