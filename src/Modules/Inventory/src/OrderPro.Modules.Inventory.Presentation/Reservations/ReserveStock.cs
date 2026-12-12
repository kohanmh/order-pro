using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveStock;

namespace OrderPro.Modules.Inventory.Presentation.Reservations;

internal sealed class ReserveStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/reservations", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockReservationResponse> result = await sender.Send(
                new ReserveStockCommand(
                    request.ProductId,
                    request.WarehouseId,
                    request.OrderItemId,
                    request.Quantity,
                    request.ExpiresAtUtc,
                    request.IdempotencyKey,
                    request.CorrelationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
        public Guid OrderItemId { get; init; }
        public decimal Quantity { get; init; }
        public DateTime ExpiresAtUtc { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public Guid CorrelationId { get; init; }
    }
}
