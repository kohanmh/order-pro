using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Commands.ReorderRouteStops;

namespace OrderPro.Modules.Ordering.Presentation.Routing;

internal sealed class ReorderRouteStops : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/routing/routes/{routeId:guid}/stops/reorder", async (
            Guid routeId,
            Request request,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DeliveryRouteResponse> result = await sender.Send(
                new ReorderRouteStopsCommand(
                    routeId,
                    request.RowVersion ?? string.Empty,
                    request.IdempotencyKey,
                    Bearer(httpContext),
                    request.Stops ?? []),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageRoutes)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    private static string Bearer(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }

    internal sealed class Request
    {
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? RowVersion { get; init; }
        public IReadOnlyList<ReorderRouteStopLine>? Stops { get; init; }
    }
}
