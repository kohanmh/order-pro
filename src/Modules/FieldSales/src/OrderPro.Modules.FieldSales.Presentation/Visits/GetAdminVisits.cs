using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class GetAdminVisits : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/visits", async (
            DateOnly? day,
            string? status,
            Guid? visitorId,
            Guid? routeId,
            int? page,
            int? pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<AdminRouteVisitResponse>> result = await sender.Send(
                new GetAdminVisitsQuery(
                    day,
                    status,
                    visitorId,
                    routeId,
                    page ?? 1,
                    pageSize ?? 20,
                    searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<PaginatedResult<AdminRouteVisitResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}
