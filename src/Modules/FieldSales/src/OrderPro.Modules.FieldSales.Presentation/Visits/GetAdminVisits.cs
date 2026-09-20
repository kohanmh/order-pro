using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.Visits;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class GetAdminVisits : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/visits", async (
            DateOnly? day,
            string? status,
            Guid? visitorId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<AdminRouteVisitResponse>> result =
                await sender.Send(new GetAdminVisitsQuery(day, status, visitorId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<AdminRouteVisitResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}
