using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.GenerateDaily;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class PlanForDay : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/plan-for-day", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<GenerateDailyVisitsResponse> result = await sender.Send(
                new GenerateDailyVisitsCommand(request.Day, request.DaysAhead),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .Produces<Result<GenerateDailyVisitsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public DateOnly? Day { get; init; }
        public int? DaysAhead { get; init; }
    }
}
