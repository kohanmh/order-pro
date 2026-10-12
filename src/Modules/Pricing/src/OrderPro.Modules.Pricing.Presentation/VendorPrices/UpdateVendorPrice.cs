using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.UpdateVendorPrice;

namespace OrderPro.Modules.Pricing.Presentation.VendorPrices;

internal sealed class UpdateVendorPrice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("pricing/admin/vendor-prices/{id:guid}", async (
            Guid id,
            Request request,
            HttpContext httpContext,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid? actor = CurrentUser.TryGetId(claims, out Guid userId) ? userId : null;
            var command = new UpdateVendorPriceCommand(
                Id: id,
                VendorProductId: request.VendorProductId,
                MinimumQuantity: request.MinimumQuantity,
                Price: request.Price,
                UnitCost: request.UnitCost,
                ValidFromUtc: request.ValidFromUtc,
                IsActive: request.IsActive,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey,
                AccessToken: AccessToken.From(httpContext),
                CustomerId: request.CustomerId,
                StoreId: request.StoreId,
                ValidUntilUtc: request.ValidUntilUtc,
                ActorUserId: actor);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateVendorPrices)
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
        public string RowVersion { get; init; } = string.Empty;
    }
}
