using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;
using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.Modules.Pricing.Presentation.Quotes;

internal sealed class ResolveProductOffers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/product-offers/resolve", async (
            Request request,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            bool isVisitorSession = VisitorStoreSessionContract.TryRead(
                httpContext.User,
                out VisitorStoreSession scope);
            if (isVisitorSession
                && (request.CustomerId != scope.CustomerId || request.StoreId != scope.StoreId))
            {
                return Results.Forbid();
            }

            _ = CurrentUser.TryGetId(httpContext.User, out Guid userId);
            var query = new ResolveProductOffersQuery(
                CustomerId: request.CustomerId,
                StoreId: request.StoreId,
                Lines: request.Lines ?? [],
                UserId: userId,
                IsVisitorSession: isVisitorSession);

            Result<ResolvedProductOffersResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPricingRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Quotes);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public IReadOnlyList<ProductOfferLineRequest>? Lines { get; init; }
    }
}
