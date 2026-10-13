using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Commands.CompleteRouteStop;

namespace OrderPro.Modules.Ordering.Presentation.Returns;

internal sealed class CompleteRouteStop2 : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/routing/routes/{routeId:guid}/stops/{stopId:guid}/complete2", async (
            Guid routeId,
            Guid stopId,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<RouteStopResponse> result = await sender.Send(
                new CompleteRouteStopCommand(
                    routeId,
                    stopId,
                    request.Action,
                    request.ProofSignatureObjectKey,
                    request.ProofPhotoObjectKey,
                    request.Latitude,
                    request.Longitude,
                    request.FailureReason,
                    request.RowVersion,
                    request.IdempotencyKey,
                    request.RecipientName,
                    request.RecipientPhone),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageReturns)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    internal sealed record Request(
        string Action,
        string? ProofSignatureObjectKey,
        string? ProofPhotoObjectKey,
        decimal? Latitude,
        decimal? Longitude,
        string? FailureReason,
        string RowVersion,
        string IdempotencyKey,
        string? RecipientName = null,
        string? RecipientPhone = null);
}
