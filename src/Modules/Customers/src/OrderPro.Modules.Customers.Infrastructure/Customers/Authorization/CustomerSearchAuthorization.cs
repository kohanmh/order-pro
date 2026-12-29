using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Authorization;

internal sealed class CustomerSearchAuthorization(
    IHttpContextAccessor httpContextAccessor,
    IStoreDelegationScope delegation) : ICustomerSearchScope, ICustomerCaller
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public Guid? Subject => Principal?.Identity?.IsAuthenticated == true
        && Guid.TryParse(Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? Principal.FindFirst(CustomClaims.Sub)?.Value, out Guid id)
        && id != Guid.Empty ? id : null;

    public bool HasPermission(string permission) => Subject.HasValue && Principal!.GetPermissions().Contains(permission);

    public async Task<Result<CustomerSearchScope>> ResolveAsync(Guid userId, CancellationToken cancellationToken)
    {
        ClaimsPrincipal? principal = httpContextAccessor.HttpContext?.User;
        if (userId == Guid.Empty || (principal is not null && Subject != userId))
        {
            return Result.Failure<CustomerSearchScope>(StoreOrderableAccess.Denied);
        }

        Result<VisitorStoreSession?> delegatedScope = await delegation.GetAsync(cancellationToken);
        if (delegatedScope.IsFailure)
        {
            return Result.Failure<CustomerSearchScope>(delegatedScope.Error);
        }

        if (delegatedScope.Value is { } visitor)
        {
            return visitor.SubjectId == userId
                ? new CustomerSearchScope(userId, false, visitor.CustomerId, visitor.StoreId)
                : Result.Failure<CustomerSearchScope>(StoreOrderableAccess.Denied);
        }

        // Use the same permission claims as the customers-read endpoint policy.
        bool canReadDirectory = principal is not null && principal.GetPermissions().Contains(CustomerDirectoryPermissions.Read);
        return new CustomerSearchScope(userId, canReadDirectory);
    }
}
