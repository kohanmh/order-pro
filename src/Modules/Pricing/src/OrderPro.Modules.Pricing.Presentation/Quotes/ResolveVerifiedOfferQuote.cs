using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;
using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.Modules.Pricing.Presentation.Quotes;

internal sealed class ResolveVerifiedOfferQuote : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/verified-offer-quote", async (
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
            var query = new ResolveVerifiedOfferQuoteQuery(
                VendorProductId: request.VendorProductId,
                Quantity: request.Quantity,
                UserId: userId,
                CustomerId: request.CustomerId,
                StoreId: request.StoreId,
                AtUtc: request.AtUtc,
                IsVisitorSession: isVisitorSession);

            Result<VerifiedOfferQuoteResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPricingRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Quotes);
    }

    internal sealed class Request
    {
        public Guid VendorProductId { get; init; }
        public int Quantity { get; init; }
        public Guid? CustomerId { get; init; }
        public Guid? StoreId { get; init; }
        public DateTime? AtUtc { get; init; }
    }
}
