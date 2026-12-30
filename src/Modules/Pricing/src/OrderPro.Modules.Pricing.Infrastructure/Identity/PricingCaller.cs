using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.Pricing.Application.Abstractions.Identity;

namespace OrderPro.Modules.Pricing.Infrastructure.Identity;

internal sealed class PricingCaller(IHttpContextAccessor accessor) : IPricingCaller
{
    public bool IsAuthenticated => accessor.HttpContext?.User.Identity?.IsAuthenticated == true;
    public bool HasPermission(string permission) =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user && user.GetPermissions().Contains(permission);
}
