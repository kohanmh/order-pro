

namespace OrderPro.Modules.Ordering.Domain.ReturnRequests;

public interface IReturnRequestRepository
{
    Task<ReturnRequest?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    void Insert(ReturnRequest request);
}
