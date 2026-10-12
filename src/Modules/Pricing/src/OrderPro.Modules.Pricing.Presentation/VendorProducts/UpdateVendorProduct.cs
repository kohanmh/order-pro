using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;

namespace OrderPro.Modules.Pricing.Presentation.VendorProducts;

internal sealed class UpdateVendorProduct : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("pricing/admin/vendor-products/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateVendorProductCommand(
                Id: id,
                VendorBranchId: request.VendorBranchId,
                ProductId: request.ProductId,
                IsActive: request.IsActive,
                MinimumQuantity: request.MinimumQuantity,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey,
                VendorSku: request.VendorSku);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateVendorProducts)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorProducts);
    }

    internal sealed class Request
    {
        public Guid VendorBranchId { get; init; }
        public Guid ProductId { get; init; }
        public string? VendorSku { get; init; }
        public int MinimumQuantity { get; init; } = 1;
        public bool IsActive { get; init; } = true;
        public string IdempotencyKey { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
    }
}
