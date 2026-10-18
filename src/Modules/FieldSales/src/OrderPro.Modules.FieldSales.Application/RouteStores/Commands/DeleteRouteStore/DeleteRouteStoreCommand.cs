using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Commands.DeleteRouteStore;

public sealed record DeleteRouteStoreCommand(Guid Id) : ICommand;
