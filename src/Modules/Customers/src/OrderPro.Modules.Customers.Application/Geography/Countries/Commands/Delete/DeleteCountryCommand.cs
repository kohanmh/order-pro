using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Delete;

public sealed record DeleteCountryCommand(int CountryId) : ICommand;