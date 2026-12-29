using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRuns;

public sealed record GetReconciliationRunsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<ReconciliationRunResponse>>;
