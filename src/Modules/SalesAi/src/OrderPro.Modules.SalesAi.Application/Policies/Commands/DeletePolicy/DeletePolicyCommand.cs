using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Policies.Commands.DeletePolicy;

public sealed record DeletePolicyCommand(Guid Id) : ICommand;
