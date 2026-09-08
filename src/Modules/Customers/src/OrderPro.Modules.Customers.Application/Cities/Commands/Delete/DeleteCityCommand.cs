using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Cities.Commands.Delete;

public sealed record DeleteCityCommand(int CityId) : ICommand;