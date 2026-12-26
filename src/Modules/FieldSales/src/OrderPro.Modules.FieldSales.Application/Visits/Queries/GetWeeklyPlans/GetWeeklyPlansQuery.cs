using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetWeeklyPlans;

public sealed record GetWeeklyPlansQuery(
    Guid SubjectId,
    int WeekOffset = 0,
    string AccessToken = "",
    string SearchTerm = "") : IQuery<WeeklyPlansResponse>;
