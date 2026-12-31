using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.RouteStores.Commands.CreateRouteStore;
using OrderPro.Modules.FieldSales.Application.RouteStores.Commands.Shared;

namespace OrderPro.Modules.FieldSales.Presentation.RouteStores;

internal sealed class CreateRouteStore : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/route-stores", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<RouteStoreResponse> result = await sender.Send(
                new CreateRouteStoreCommand(
                    request.RouteId,
                    request.StoreId,
                    request.CustomerId,
                    request.Sequence,
                    request.Latitude,
                    request.Longitude,
                    request.NfcTagUid,
                    request.QrCode,
                    request.IsActive,
                    request.StoreIsActive),
                cancellationToken);
            return result.Match(
                store => Results.Created($"/fieldsales/admin/route-stores/{store.Id}", store),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.RouteStores);
    }

    internal sealed class Request
    {
        public Guid RouteId { get; init; }
        public Guid StoreId { get; init; }
        public Guid CustomerId { get; init; }
        public int Sequence { get; init; }
        public decimal? Latitude { get; init; }
        public decimal? Longitude { get; init; }
        public string? NfcTagUid { get; init; }
        public string? QrCode { get; init; }
        public bool IsActive { get; init; } = true;
        public bool StoreIsActive { get; init; } = true;
    }
}
