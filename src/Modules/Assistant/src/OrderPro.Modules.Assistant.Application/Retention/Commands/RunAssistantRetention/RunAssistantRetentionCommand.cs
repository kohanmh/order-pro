using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Retention.Commands.RunAssistantRetention;

public sealed record RunAssistantRetentionCommand : ICommand<int>;
