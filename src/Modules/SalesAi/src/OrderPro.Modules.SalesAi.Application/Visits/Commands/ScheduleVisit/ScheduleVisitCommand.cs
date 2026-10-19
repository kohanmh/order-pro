using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.ScheduleVisit;

public sealed record ScheduleVisitCommand(Guid VisitorUserId, Guid? CustomerId, DateTime StartsAtUtc, DateTime EndsAtUtc) : ICommand<Guid>;
