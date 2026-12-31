using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.Override;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class OverrideVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/visits/{id:guid}/override", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            bool hasManage = CurrentUser.HasPermission(claims, Permissions.ManageFieldSales);
            Result<AdminRouteVisitResponse> result = await sender.Send(
                new OverrideVisitCommand(id, actorId, request.Reason, hasManage),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public string Reason { get; init; } = string.Empty;
    }
}
