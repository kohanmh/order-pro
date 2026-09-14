using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class MapStoreVendorBranch : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("stores/{storeId:guid}/vendor-branches", async (
            Guid storeId,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new MapStoreVendorBranchCommand(
                storeId,
                request.VendorId,
                request.VendorBranchId,
                request.ActualBranchVendorId,
                request.IdempotencyKey);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/stores/{storeId}/vendor-branches/{id}", new { id }),
                ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stores);
    }

    internal sealed class Request
    {
        public Guid VendorId { get; init; }
        public Guid VendorBranchId { get; init; }
        public Guid ActualBranchVendorId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
