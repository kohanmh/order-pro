using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.Modules.Notification.Application.Abstractions.Security;
using OrderPro.Modules.Notification.Application.PublicApi;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Notification.Bootstrapper;

internal sealed class NotificationReminderApiFactory : IModulePublicApiFactory<INotificationReminderApi>
{
    public static INotificationReminderApi Create(IServiceProvider provider) =>
        new NotificationReminderApi(provider.GetRequiredService<ISender>(),
            provider.GetRequiredService<IOptions<NotificationInternalOptions>>().Value);
}
