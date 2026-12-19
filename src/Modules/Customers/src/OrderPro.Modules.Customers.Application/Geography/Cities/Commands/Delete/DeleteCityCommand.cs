using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Delete;

public sealed record DeleteCityCommand(int CityId) : ICommand;