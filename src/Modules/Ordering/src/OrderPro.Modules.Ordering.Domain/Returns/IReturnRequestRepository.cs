namespace OrderPro.Modules.Ordering.Domain.Returns;

public interface IReturnRequestRepository
{
    Task<ReturnRequest?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    void Insert(ReturnRequest request);
}
