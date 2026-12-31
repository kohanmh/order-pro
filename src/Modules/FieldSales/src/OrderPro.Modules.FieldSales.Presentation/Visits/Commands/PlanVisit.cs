using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.Plan;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class PlanVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/visits", async (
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
                new PlanVisitCommand(
                    subjectId,
                    request.RouteId,
                    request.StoreId,
                    request.CustomerId,
                    request.VisitDate,
                    request.Sequence,
                    request.ClientOperationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public Guid RouteId { get; init; }
        public Guid StoreId { get; init; }
        public Guid CustomerId { get; init; }
        public DateTime VisitDate { get; init; }
        public int Sequence { get; init; }
        public string ClientOperationId { get; init; } = string.Empty;
    }
}
