using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Abstractions.Channels;

public sealed record ChannelSendResult(ProviderOutcome Outcome, string? Error = null);
