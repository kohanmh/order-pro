using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;

using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class MapStoreVendorBranch : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapPost("{storeId:guid}/vendor-branches", async (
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
        .RequireAuthorization(Permissions.Manage);
    }

    internal sealed class Request
    {
        public Guid VendorId { get; init; }
        public Guid VendorBranchId { get; init; }
        public Guid ActualBranchVendorId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
