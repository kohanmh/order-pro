using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.Complete;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class CompleteVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/visits/complete", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<FieldSalesResourceResponse> result = await sender.Send(
                new CompleteVisitCommand(subjectId, request.VisitId, request.Outcome, request.Note, request.AssistedOrderId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public Guid VisitId { get; init; }
        public string Outcome { get; init; } = string.Empty;
        public string? Note { get; init; }
        public Guid? AssistedOrderId { get; init; }
    }
}
