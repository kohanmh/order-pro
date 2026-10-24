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
            DateTime start = request.ScheduledAtUtc.Year > 1 ? request.ScheduledAtUtc : request.StartsAtUtc;
            DateTime end = request.EndsAtUtc.Year > 1 ? request.EndsAtUtc : start.AddHours(1);
            Guid visitorId = request.UserId != Guid.Empty ? request.UserId : request.VisitorUserId;
            Result<Guid> result = await sender.Send(
                new ScheduleVisitCommand(
                    visitorId,
                    request.CustomerId,
                    start,
                    end,
                    request.StoreId,
                    request.BriefingId,
                    request.OpportunityId,
                    request.JourneyRunId,
                    request.Channel),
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
        public Guid VisitorUserId { get; init; }
        public Guid? CustomerId { get; init; }
        public Guid? StoreId { get; init; }
        public Guid? BriefingId { get; init; }
        public Guid? OpportunityId { get; init; }
        public Guid? JourneyRunId { get; init; }
        public DateTime ScheduledAtUtc { get; init; }
        public DateTime StartsAtUtc { get; init; }
        public DateTime EndsAtUtc { get; init; }
        public string? Channel { get; init; }
    }
}
