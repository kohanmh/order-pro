using OrderPro.Modules.Ordering.Application.Orders.Queries.GetDiscountCommitIssues;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;

internal partial interface IOrdersQueryRepository
{
    Task<IReadOnlyList<GetDiscountCommitIssuesQueryHandler.CommitIssueRow>> GetDiscountCommitIssuesAsync(int limit, CancellationToken cancellationToken);
}
