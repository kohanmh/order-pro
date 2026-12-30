#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public enum DistributorTransferState : byte
{
    AwaitingInternalCompletion = 0,
    ReadyToSend = 1,
    Dispatching = 2,
    SentAwaitingResult = 3,
    AcceptedAwaitingStock = 4,
    Reconciled = 5,
    Rejected = 6,
    CancelledBeforeDispatch = 7,
    OutcomeUnknown = 8,
    ManualReview = 9
}
