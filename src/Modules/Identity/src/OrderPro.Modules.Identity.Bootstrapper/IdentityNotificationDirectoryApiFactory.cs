using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.PushSubscriptions.PublicApi;
using OrderPro.Modules.Identity.PublicApi.Notifications;

namespace OrderPro.Modules.Identity.Bootstrapper;

internal sealed class IdentityNotificationDirectoryApiFactory : IModulePublicApiFactory<IIdentityNotificationDirectoryApi>
{
    public static IIdentityNotificationDirectoryApi Create(IServiceProvider provider) =>
        new IdentityNotificationDirectoryApi(provider.GetRequiredService<ISender>(),
            provider.GetRequiredService<IOptions<IdentityInternalOptions>>().Value);
}
