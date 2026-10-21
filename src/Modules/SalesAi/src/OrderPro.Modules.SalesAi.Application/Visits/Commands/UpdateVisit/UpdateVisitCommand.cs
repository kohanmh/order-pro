using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.UpdateVisit;

public sealed record UpdateVisitCommand(
    Guid Id,
    Guid VisitorUserId,
    Guid? CustomerId,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    Guid? StoreId = null,
    Guid? BriefingId = null,
    Guid? OpportunityId = null,
    Guid? JourneyRunId = null,
    string? Channel = null,
    string? MetadataJson = null,
    string? FollowupJson = null,
    string? Outcome = null) : ICommand;
