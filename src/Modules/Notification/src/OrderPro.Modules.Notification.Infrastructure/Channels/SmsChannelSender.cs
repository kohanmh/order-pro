using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class SmsChannelSender(
    IIdentityRuntimeSettingsApi identity,
    IOptions<SmsOptions> options,
    IEnumerable<ISmsProviderSender> providers,
    ILogger<SmsChannelSender> logger) : IChannelSender
{
    public NotificationChannel Channel => NotificationChannel.Sms;

    public async Task<ChannelSendResult> SendAsync(Delivery delivery, CancellationToken cancellationToken = default)
    {
        string selected = await identity.GetStringRuntimeSettingAsync(
            "SMS_PROVIDER", options.Value.Provider, cancellationToken);
        ISmsProviderSender? sender = providers.FirstOrDefault(item =>
            item.Provider.Equals(selected, StringComparison.OrdinalIgnoreCase));
        if (sender is null)
        {
            return new ChannelSendResult(ProviderOutcome.Failed, "sms-provider-unsupported");
        }
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("SMS provider selected Provider={Provider} DeliveryId={DeliveryId}", sender.Provider, delivery.Id);
        }
        // A failure never triggers a second provider for the same attempt.
        return await sender.SendAsync(delivery, cancellationToken);
    }
}
