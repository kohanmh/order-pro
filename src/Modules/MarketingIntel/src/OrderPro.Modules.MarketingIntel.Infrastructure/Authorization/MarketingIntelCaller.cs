using Microsoft.AspNetCore.Http;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Authorization;

internal sealed class MarketingIntelCaller(IHttpContextAccessor context) : IMarketingIntelCaller
{
    public bool IsAuthenticated => context.HttpContext?.User.Identity?.IsAuthenticated == true;
}
