using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuotes;

namespace OrderPro.Modules.Pricing.Presentation.Quotes;

internal sealed class ResolveVerifiedOfferQuotes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/verified-offer-quotes", async (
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
            var query = new ResolveVerifiedOfferQuotesQuery(
                request.Items,
                userId,
                request.CustomerId,
                request.StoreId,
                request.AtUtc,
                IsVisitorSession: isVisitorSession);

            Result<VerifiedOfferQuotesResponse> result = await sender.Send(query, cancellationToken);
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
        public IReadOnlyList<VerifiedOfferRequest> Items { get; init; } = [];
        public DateTime? AtUtc { get; init; }
    }
}
