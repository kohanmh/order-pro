using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Policies.Commands.CreateSalesPolicy;

public sealed record CreateSalesPolicyCommand(
    string Name,
    string? RuleJson,
    SalesPolicyFields? Fields = null) : ICommand<Guid>;
