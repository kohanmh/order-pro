using OrderPro.Modules.FieldSales.Application.Visits.Commands.StoreSessions;
using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class OpenVisitorStoreSession : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/visits/{visitId:guid}/store-session", async (
            Guid visitId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<StoreSessionOpenResult> result = await sender.Send(
                new OpenStoreSessionCommand(subjectId, visitId), cancellationToken);
            if (result.IsFailure)
            {
                return ApiResults.Problem(result);
            }

            return result.Value.Forbidden
                ? Results.Forbid()
                : Results.Ok(new StoreSessionResponse(
                    result.Value.Session, result.Value.VisitId, result.Value.CustomerId, result.Value.StoreId));
        })
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed record StoreSessionResponse(
        string Session,
        Guid VisitId,
        Guid CustomerId,
        Guid StoreId);
}
