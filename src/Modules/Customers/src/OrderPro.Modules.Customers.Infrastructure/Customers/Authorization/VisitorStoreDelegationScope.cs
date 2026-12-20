using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Authorization;

internal sealed class VisitorStoreDelegationScope(
    IHttpContextAccessor httpContextAccessor,
    ICacheService? cache = null) : IStoreDelegationScope
{
    public async Task<Result<VisitorStoreSession?>> GetAsync(CancellationToken cancellationToken)
    {
        HttpContext? context = httpContextAccessor.HttpContext;
        if (context is null)
        {
            return Result.Success<VisitorStoreSession?>(null);
        }

        string handle = context.Request.Headers[VisitorStoreSessionContract.HeaderName].ToString().Trim();
        if (handle.Length == 0 && !context.User.HasClaim(claim =>
                claim.Type is VisitorStoreSessionContract.ActorClaim or VisitorStoreSessionContract.VisitClaim
                    or VisitorStoreSessionContract.CustomerClaim or VisitorStoreSessionContract.StoreClaim))
        {
            return Result.Success<VisitorStoreSession?>(null);
        }

        if (handle.Length == 0 || context.User.Identity?.IsAuthenticated != true || cache is null
            || !VisitorStoreSessionContract.TryRead(context.User, out VisitorStoreSession claims)
            || claims.SubjectId == Guid.Empty || claims.ActorId == Guid.Empty || claims.VisitId == Guid.Empty
            || claims.CustomerId == Guid.Empty || claims.StoreId == Guid.Empty)
        {
            return Result.Failure<VisitorStoreSession?>(StoreOrderableAccess.Denied);
        }

        // The host middleware resolves the handle and validates the live visit before attaching these claims.
        VisitorStoreSession? session = await cache.GetAsync<VisitorStoreSession>(
            VisitorStoreSessionContract.CacheKey(handle), cancellationToken);
        return session == claims
            ? Result.Success<VisitorStoreSession?>(session)
            : Result.Failure<VisitorStoreSession?>(StoreOrderableAccess.Denied);
    }
}
