using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;

public sealed record CreateCityCommand(int ProvinceId, string Name) : ICommand<int>;