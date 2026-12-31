using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Application.Abstractions.Security;

public interface INotificationCaller
{
    Task<Result<ClaimsPrincipal>> AuthorizeAsync(string? policy, CancellationToken cancellationToken);
}
