using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Delete;

public sealed record DeleteProvinceCommand(int ProvinceId) : ICommand;