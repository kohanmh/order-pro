using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Countries.Commands.Delete;

public sealed record DeleteCountryCommand(int CountryId) : ICommand;