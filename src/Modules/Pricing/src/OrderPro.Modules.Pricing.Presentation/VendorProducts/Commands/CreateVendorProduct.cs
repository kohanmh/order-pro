using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;

namespace OrderPro.Modules.Pricing.Presentation.VendorProducts;

internal sealed class CreateVendorProduct : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/admin/vendor-products", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateVendorProductCommand(
                VendorId:request.VendorId,
                VendorBranchId: request.VendorBranchId,
                ProductId: request.ProductId,
                IdempotencyKey: request.IdempotencyKey,
                VendorSku: request.VendorSku,
                MinimumQuantity: request.MinimumQuantity,
                IsActive: request.IsActive);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/pricing/admin/vendor-products/{id}", new { id }),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreateVendorProducts)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorProducts);
    }

    internal sealed class Request
    {
        public Guid VendorId { get; init; }
        public Guid VendorBranchId { get; init; }
        public Guid ProductId { get; init; }
        public string? VendorSku { get; init; }
        public int? MinimumQuantity { get; init; }
        public bool IsActive { get; init; } = true;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
