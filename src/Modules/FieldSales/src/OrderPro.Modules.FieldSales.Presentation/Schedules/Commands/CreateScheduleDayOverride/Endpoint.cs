using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Commands.Create;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Presentation.Schedules.CreateScheduleDayOverride;

internal sealed class Endpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/exceptions", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ScheduleExceptionResponse> result = await sender.Send(
                new CreateScheduleExceptionCommand(
                    request.Date,
                    request.RouteId,
                    request.VisitorId,
                    request.Action,
                    request.ReplacementVisitorId,
                    request.Reason),
                cancellationToken);
            return result.Match(
                exception => Results.Created($"/fieldsales/admin/exceptions/{exception.Id}", exception),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Schedules);
    }
}
