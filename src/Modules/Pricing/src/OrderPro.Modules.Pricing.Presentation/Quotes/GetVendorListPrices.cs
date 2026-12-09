using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;

namespace OrderPro.Modules.Pricing.Presentation.Quotes;

internal sealed class GetVendorListPrices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/vendor-list-prices", async (
            Request request,
            HttpContext httpContext,
            IVisitorSalesScopeClient visitorScopeClient,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (VisitorStoreSessionContract.TryRead(httpContext.User, out VisitorStoreSession scope)
                && (request.CustomerId != scope.CustomerId || request.StoreId != scope.StoreId))
            {
                return Results.Forbid();
            }

            Result<VisitorSalesScope?> visitorScope = await VisitorPricingScope.ResolveAsync(
                httpContext,
                visitorScopeClient,
                cancellationToken);
            if (visitorScope.IsFailure)
            {
                return ApiResults.Problem(visitorScope);
            }

            _ = CurrentUser.TryGetId(httpContext.User, out Guid userId);
            Result<IReadOnlyList<VendorListPriceResponse>> result = await sender.Send(
                new GetVendorListPricesQuery(
                    request.Items ?? [],
                    request.VendorId,
                    request.CustomerId,
                    request.StoreId,
                    visitorScope.Value?.VendorBranchId,
                    visitorScope.Value is { Restricted: true } restricted
                        ? restricted.ProductIds
                        : null,
                    UserId: userId),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPricingRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Quotes);
    }

    internal sealed class Request
    {
        public IReadOnlyList<VendorListPriceItem>? Items { get; init; }
        public Guid? VendorId { get; init; }
        public Guid? CustomerId { get; init; }
        public Guid? StoreId { get; init; }
    }
}
