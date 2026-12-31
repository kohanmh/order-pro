namespace OrderPro.Modules.Ordering.Domain.ReturnItems;

public interface IReturnItemCommandRepository : IGenericCommandRepository<ReturnItem, Guid>
{
    Task<IReadOnlyList<ReturnItem>> ListByReturnAsync(
        Guid returnRequestId,
        CancellationToken cancellationToken = default);

}
