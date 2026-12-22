using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrice;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class PreviewProductPrice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/promotions/price-preview", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid userId = Guid.Empty;
            if (request.CustomerId is Guid customerId && customerId != Guid.Empty
                && !CurrentUser.TryGetId(claims, out userId))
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
                    request.VendorId,
                    request.StoreId,
                    userId,
                    ResolveAudienceFromServer: request.CustomerId is Guid scopedCustomer && scopedCustomer != Guid.Empty),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public long UnitPriceMinorUnits { get; init; }
        public int Quantity { get; init; }
        public int PiecesPerCarton { get; init; }
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public Guid? CustomerId { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public Guid? VendorId { get; init; }
        public Guid? StoreId { get; init; }
    }
}
