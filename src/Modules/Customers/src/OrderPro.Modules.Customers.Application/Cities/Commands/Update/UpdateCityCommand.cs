using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Cities.Commands.Update;

public sealed record UpdateCityCommand(
    int CityId,
    int ProvinceId,
    string Name) : ICommand;