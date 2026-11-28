

namespace OrderPro.Modules.Ordering.Domain.ReturnItems;

public interface IReturnItemRepository
{
    Task<IReadOnlyList<ReturnItem>> ListByReturnAsync(
        Guid returnRequestId,
        CancellationToken cancellationToken = default);

    void Insert(ReturnItem item);
}
