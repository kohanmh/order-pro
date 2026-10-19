using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetTodayPlan;

public sealed record GetTodayPlanQuery(Guid SubjectId, DateOnly? Day) : IQuery<DailyVisitSummaryResponse>;
