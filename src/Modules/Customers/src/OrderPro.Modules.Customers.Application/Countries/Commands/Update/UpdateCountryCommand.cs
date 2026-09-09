using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Countries.Commands.Update;

public sealed record UpdateCountryCommand(
    int CountryId,
    string Name,
    string Code) : ICommand;