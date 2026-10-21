using System.Text.Json;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Visits.Commands.UpdateVisit;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class UpdateVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("sales-ai/visits/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(ToCommand(id, request), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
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
        public string? Outcome { get; init; }
        public JsonElement MetadataJson { get; init; }
        public JsonElement FollowupJson { get; init; }
    }

    internal static UpdateVisitCommand ToCommand(Guid id, Request request)
    {
        Guid visitorId = request.UserId != Guid.Empty ? request.UserId : request.VisitorUserId;
        DateTime start = request.ScheduledAtUtc.Year > 1 ? request.ScheduledAtUtc : request.StartsAtUtc;
        DateTime end = request.EndsAtUtc.Year > 1 ? request.EndsAtUtc : start.AddHours(1);
        return new UpdateVisitCommand(
            id,
            visitorId,
            request.CustomerId,
            start,
            end,
            request.StoreId,
            request.BriefingId,
            request.OpportunityId,
            request.JourneyRunId,
            request.Channel,
            ToJsonText(request.MetadataJson),
            ToJsonText(request.FollowupJson),
            request.Outcome);
    }

    private static string? ToJsonText(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            _ => value.GetRawText()
        };
    }
}
