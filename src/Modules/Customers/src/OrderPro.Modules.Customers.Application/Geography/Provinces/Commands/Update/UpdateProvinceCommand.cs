using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Update;

public sealed record UpdateProvinceCommand(
    int ProvinceId,
    int CountryId,
    string Name,
    string Code) : ICommand;