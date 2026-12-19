using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;

public sealed record CreateProvinceCommand(
    int CountryId,
    string Name,
    string Code) : ICommand<int>;