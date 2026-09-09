using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Provinces.Commands.Delete;

public sealed record DeleteProvinceCommand(int ProvinceId) : ICommand;