using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Engagement.Application.Abstractions.Security;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal static class InternalKey
{
    public static bool Matches(HttpContext httpContext, string configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return false;
        }

        byte[] provided = Encoding.UTF8.GetBytes(httpContext.Request.Headers["X-Internal-Key"].ToString());
        byte[] expected = Encoding.UTF8.GetBytes(configured);
        return provided.Length == expected.Length && CryptographicOperations.FixedTimeEquals(provided, expected);
    }
}

internal sealed class InternalPreviewProductPrice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/internal/promotions/price-preview", async (
            PreviewProductPrice.Request request,
            HttpContext httpContext,
            IOptions<EngagementInternalOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            Result<ProductPricePreviewResponse> result = await sender.Send(
                new PreviewProductPriceQuery(
                    request.ProductId,
                    request.UnitPriceMinorUnits,
                    request.Quantity,
                    request.PiecesPerCarton,
                    request.CategoryIds ?? [],
                    request.CustomerId,
                    request.CustomerCategoryIds ?? [],
                    request.StoreCategoryIds ?? [],
                    request.VendorId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}
