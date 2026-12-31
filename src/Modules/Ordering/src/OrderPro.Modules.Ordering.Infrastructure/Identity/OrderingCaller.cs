using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;

namespace OrderPro.Modules.Ordering.Infrastructure.Identity;

internal sealed class OrderingCaller(IHttpContextAccessor context) : IOrderingCaller
{
    public bool CanReadOrders => context.HttpContext?.User is { Identity.IsAuthenticated: true } user
        && user.GetPermissions().Contains("orders-read");
}
