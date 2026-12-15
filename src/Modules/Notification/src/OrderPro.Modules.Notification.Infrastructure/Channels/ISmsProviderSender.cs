using OrderPro.Modules.Notification.Application.Abstractions.Channels;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal interface ISmsProviderSender : IChannelSender
{
    string Provider { get; }
}
