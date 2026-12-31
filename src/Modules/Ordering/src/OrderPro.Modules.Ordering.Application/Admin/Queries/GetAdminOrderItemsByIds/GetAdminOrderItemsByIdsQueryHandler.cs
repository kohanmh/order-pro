using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItemsByIds;

internal sealed class GetAdminOrderItemsByIdsQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<GetAdminOrderItemsByIdsQuery, IReadOnlyList<AdminOrderItemResponse>>
{
    public async Task<Result<IReadOnlyList<AdminOrderItemResponse>>> Handle(
        GetAdminOrderItemsByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. request.Ids.Where(id => id != Guid.Empty).Distinct().Take(250)];
        if (ids.Length == 0)
        {
            return Array.Empty<AdminOrderItemResponse>();
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Result.Success(await repository.GetAdminOrderItemsByIdsAsync(ids, cancellationToken));
    }
}
