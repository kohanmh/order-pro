namespace OrderPro.Modules.Ordering.Domain.Returns;

public interface IReturnItemRepository
{
    Task<IReadOnlyList<ReturnItem>> ListByReturnAsync(
        Guid returnRequestId,
        CancellationToken cancellationToken = default);

    void Insert(ReturnItem item);
}
