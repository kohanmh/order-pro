using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;

namespace OrderPro.Modules.SalesAi.Infrastructure.Authorization;

internal sealed class SalesAiCaller(IHttpContextAccessor accessor, IAuthorizationService authorization) : ISalesAiCaller
{
    public async Task<Guid?> GetAuthorizedVisitorAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (accessor.HttpContext is not { User.Identity.IsAuthenticated: true } context ||
            !(await authorization.AuthorizeAsync(context.User, null, "sales-ai:visits:write")).Succeeded)
        {
            return null;
        }
        return context.User.GetUserId();
    }
}