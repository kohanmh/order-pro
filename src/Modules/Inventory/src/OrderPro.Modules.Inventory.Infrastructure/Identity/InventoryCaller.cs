using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.Inventory.Application.Abstractions.Identity;

namespace OrderPro.Modules.Inventory.Infrastructure.Identity;

internal sealed class InventoryCaller(IHttpContextAccessor accessor, IAuthorizationService authorization) : IInventoryCaller
{
    public async Task<bool> IsAuthorizedAsync(string permission) => accessor.HttpContext is { User.Identity.IsAuthenticated: true } context
        && (await authorization.AuthorizeAsync(context.User, permission)).Succeeded;
}
