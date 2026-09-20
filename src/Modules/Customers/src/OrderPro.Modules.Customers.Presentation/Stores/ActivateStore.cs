using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Stores.Commands.Activation;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class ActivateStore : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapPatch("{id:guid}/activation", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new StoreActivationCommand(
                StoreId: id,
                IsActive: request.IsActive,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public bool IsActive { get; init; }
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}