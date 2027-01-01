using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;

namespace OrderPro.Modules.Ordering.Infrastructure.Identity;

internal sealed class OrderingCartCaller(IHttpContextAccessor context, IAuthorizationService authorization) : IOrderingCartCaller
{
    public async Task<OrderingCartCallerIdentity?> AuthorizeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (context.HttpContext is not { User.Identity.IsAuthenticated: true } request)
        {
            return null;
        }
        string header = request.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) || header["Bearer ".Length..].Trim().Length == 0)
        {
            return null;
        }
        if (!(await authorization.AuthorizeAsync(request.User, null, "customer-carts:write")).Succeeded)
        {
            return null;
        }
        string token = header["Bearer ".Length..].Trim();
        if (VisitorStoreSessionContract.TryRead(request.User, out VisitorStoreSession session))
        {
            return session.ActorId != Guid.Empty && session.SubjectId != Guid.Empty
                ? new OrderingCartCallerIdentity(session.ActorId, session.SubjectId, true, token) : null;
        }
        string[] subjects = request.User.FindAll("sub").Select(claim => claim.Value).ToArray();
        return subjects.Length == 1 && Guid.TryParse(subjects[0], out Guid actor) && actor != Guid.Empty
            ? new OrderingCartCallerIdentity(actor, actor, false, token) : null;
    }
}