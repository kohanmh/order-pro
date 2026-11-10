using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveBulkEffectivePrices;

namespace OrderPro.Modules.Pricing.Presentation.Quotes;

internal sealed class ResolveBulkEffectivePrices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/effective-prices/bulk", async (
            Request request,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new ResolveBulkEffectivePricesQuery(
                Items: request.Items ?? [],
                AccessToken: AccessToken.From(httpContext));

            Result<BulkEffectivePriceResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPricingRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Quotes);
    }

    internal sealed class Request
    {
        public IReadOnlyList<ResolveEffectivePriceItem>? Items { get; init; }
    }
}
