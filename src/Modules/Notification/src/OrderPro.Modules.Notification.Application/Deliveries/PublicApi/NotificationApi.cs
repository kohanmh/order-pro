using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueOtp;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Notification.Application.PublicApi;

[ModulePublicApi(typeof(INotificationApi))]
internal sealed class NotificationApi(ISender sender) : INotificationApi
{
    public Task<Result<int>> EnqueueOtpAsync(
        IReadOnlyCollection<string> mobiles,
        string code,
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        sender.Send(new EnqueueOtpCommand(mobiles, code, idempotencyKey), cancellationToken);
}
