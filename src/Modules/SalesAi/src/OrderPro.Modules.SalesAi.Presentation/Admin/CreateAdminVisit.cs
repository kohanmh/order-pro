using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Visits.Commands.ScheduleVisit;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateAdminVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/sales-ai/visits", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            DateTime start = request.ScheduledAtUtc;
            Result<Guid> result = await sender.Send(
                new ScheduleVisitCommand(request.UserId, request.CustomerId, start, start.AddHours(1)),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WriteVisits)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public Guid UserId { get; init; }
        public Guid? CustomerId { get; init; }
        public DateTime ScheduledAtUtc { get; init; }
    }
}
