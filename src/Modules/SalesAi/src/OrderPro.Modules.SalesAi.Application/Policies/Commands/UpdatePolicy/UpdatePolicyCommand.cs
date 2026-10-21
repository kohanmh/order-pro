using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Policies.Commands.UpdatePolicy;

public sealed record UpdatePolicyCommand(
    Guid Id,
    string Name,
    string? RuleJson = null,
    SalesPolicyFields? Fields = null) : ICommand;
