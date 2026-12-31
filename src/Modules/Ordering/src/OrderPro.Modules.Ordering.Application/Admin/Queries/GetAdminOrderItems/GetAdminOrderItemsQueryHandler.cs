using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItems;

internal sealed class GetAdminOrderItemsQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<GetAdminOrderItemsQuery, IReadOnlyList<AdminOrderItemResponse>>
{
    public async Task<Result<IReadOnlyList<AdminOrderItemResponse>>> Handle(
        GetAdminOrderItemsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        return Result.Success(await repository.GetAdminOrderItemsAsync(request.OrderId, search, cancellationToken));
    }
}
