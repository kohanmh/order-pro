using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.AdminPlan;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class AdminPlanVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/visits", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<FieldSalesResourceResponse> result = await sender.Send(
                new AdminPlanVisitCommand(
                    request.VisitorId,
                    request.RouteId,
                    request.StoreId,
                    request.VisitDate),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .Produces<Result<FieldSalesResourceResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public Guid VisitorId { get; init; }
        public Guid RouteId { get; init; }
        public Guid StoreId { get; init; }
        public DateOnly VisitDate { get; init; }
    }
}
