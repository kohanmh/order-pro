using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class GetCartDiscountSuggestions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/carts/{id:guid}/discount-suggestions", async (
            Guid id,
            Guid? paymentMethodId,
            Guid? vendorBranchId,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            IFieldSalesApi fieldSales,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid userId)
                || !CurrentUser.TryGetBearer(httpRequest, out string bearer))
            {
                return Results.Unauthorized();
            }

            IReadOnlySet<Guid>? allowedProductIds = null;
            if (vendorBranchId.HasValue
                && VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession session))
            {
                FieldSalesVisitorScopeLookup visitor = await fieldSales.GetVisitorSalesScopeAsync(
                    session.ActorId, cancellationToken);
                if (visitor.Status != FieldSalesVisitorScopeStatus.Available || visitor.Scope is null)
                {
                    return Results.Forbid();
                }
                if (visitor.Scope.Restricted)
                {
                    if (visitor.Scope.VendorBranchId != vendorBranchId)
                    {
                        return Results.Forbid();
                    }
                    allowedProductIds = visitor.Scope.ProductIds;
                }
            }

            Result<CartDiscountSuggestionsPageResponse> result = await sender.Send(
                new GetCartDiscountSuggestionsQuery(
                    userId, id, bearer, paymentMethodId, vendorBranchId, allowedProductIds),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .Produces<Result<CartDiscountSuggestionsPageResponse>>(
            StatusCodes.Status200OK,
            "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }
}
