using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.ApplyDistributorTransferStatus;

public sealed record ApplyDistributorTransferStatusCommand(
    Guid EventId,
    Guid OrderId,
    Guid VendorOrderId,
    Guid VendorBranchId,
    string TransferState,
    string? ExternalOrderId,
    string? ExternalInvoiceId,
    string? ExternalInvoiceNumber,
    string? ExternalStatusCode,
    bool RejectVendorOrder) : ICommand;
