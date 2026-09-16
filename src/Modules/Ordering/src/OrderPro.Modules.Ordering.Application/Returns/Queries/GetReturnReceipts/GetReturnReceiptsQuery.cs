using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Queries.GetReturnReceipts;

public sealed record GetReturnReceiptsQuery(Guid? ReturnRequestId) : IQuery<IReadOnlyList<ReturnReceiptResponse>>;
