using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.CreateVendorPrice;

namespace OrderPro.Modules.Pricing.Presentation.VendorPrices;

internal sealed class CreateVendorPrice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/admin/vendor-prices", async (
            Request request,
            HttpContext httpContext,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid? createdBy = CurrentUser.TryGetId(claims, out Guid userId) ? userId : null;
            var command = new CreateVendorPriceCommand(
                VendorProductId: request.VendorProductId,
                MinimumQuantity: request.MinimumQuantity,
                Price: request.Price,
                UnitCost: request.UnitCost,
                ValidFromUtc: request.ValidFromUtc,
                IdempotencyKey: request.IdempotencyKey,
                AccessToken: AccessToken.From(httpContext),
                CustomerId: request.CustomerId,
                StoreId: request.StoreId,
                ValidUntilUtc: request.ValidUntilUtc,
                IsActive: request.IsActive,
                CreatedByUserId: createdBy);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/pricing/admin/vendor-prices/{id}", new { id }),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreateVendorPrices)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorPrices);
    }

    internal sealed class Request
    {
        public Guid VendorProductId { get; init; }
        public Guid? CustomerId { get; init; }
        public Guid? StoreId { get; init; }
        public int MinimumQuantity { get; init; } = 1;
        public decimal Price { get; init; }
        public decimal UnitCost { get; init; }
        public DateTime ValidFromUtc { get; init; }
        public DateTime? ValidUntilUtc { get; init; }
        public bool IsActive { get; init; } = true;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
