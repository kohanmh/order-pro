using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Queries.GetReturnReceipts;

namespace OrderPro.Modules.Ordering.Application.Returns.Queries.Persistence;

internal partial interface IReturnsQueryRepository
{
    Task<IReadOnlyList<GetReturnReceiptsQueryHandler.ReceiptRow>> GetReturnReceiptsHeadersAsync(Guid? returnRequestId, CancellationToken cancellationToken);
}
