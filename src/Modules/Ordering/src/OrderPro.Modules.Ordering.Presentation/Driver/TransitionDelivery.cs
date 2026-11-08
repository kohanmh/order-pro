using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Deliveries;
using OrderPro.Modules.Ordering.Application.Deliveries.Commands.TransitionDelivery;

namespace OrderPro.Modules.Ordering.Presentation.Driver;

internal sealed class TransitionDelivery : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("driver/deliveries/{assignmentId:guid}/transition", async (
            Guid assignmentId,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid driverId))
            {
                return Results.Unauthorized();
            }

            Result<DeliveryAssignmentResponse> result = await sender.Send(
                new TransitionDeliveryCommand(
                    assignmentId,
                    driverId,
                    request.Action,
                    request.ProofObjectKey,
                    request.ProofContentType,
                    request.RecipientName,
                    request.FailureReason,
                    request.ClientOperationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DriverRoutes)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Driver);
    }

    internal sealed record Request(
        string Action,
        string? ProofObjectKey,
        string? ProofContentType,
        string? RecipientName,
        string? FailureReason,
        string ClientOperationId);
}
