using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Countries.Commands.Create;

public sealed record CreateCountryCommand(
    string Name,
    string Code) : ICommand<int>;