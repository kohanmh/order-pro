using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

public sealed record ListVisitsQuery : IQuery<IReadOnlyList<ListedVisit>>;
