using OrderPro.BuildingBlocks.Domain;
#pragma warning disable S3453
namespace OrderPro.Modules.Ordering.Domain.Orders;

public sealed class DistributorVendorOrderStatus : Entity<Guid>
{
    private DistributorVendorOrderStatus()
    {
    }

    private DistributorVendorOrderStatus(Guid vendorOrderId) : base(vendorOrderId) { }
    public Guid VendorOrderId => Id;
    public Guid OrderId { get; private set; }
    public Guid VendorBranchId { get; private set; }
    public string TransferState { get; private set; } = string.Empty;
    public string? ExternalOrderId { get; private set; }
    public string? ExternalInvoiceId { get; private set; }
    public string? ExternalInvoiceNumber { get; private set; }
    public string? ExternalStatusCode { get; private set; }
    public string CompensationState { get; private set; } = "None";
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static DistributorVendorOrderStatus Create(
        Guid vendorOrderId,
        Guid orderId,
        Guid vendorBranchId,
        string transferState,
        string? externalOrderId,
        string? externalInvoiceId,
        string? externalInvoiceNumber,
        string? externalStatusCode,
        string compensationState,
        DateTime now) =>
        new(vendorOrderId)
        {
            OrderId = orderId,
            VendorBranchId = vendorBranchId,
            TransferState = transferState,
            ExternalOrderId = externalOrderId,
            ExternalInvoiceId = externalInvoiceId,
            ExternalInvoiceNumber = externalInvoiceNumber,
            ExternalStatusCode = externalStatusCode,
            CompensationState = compensationState,
            UpdatedAtUtc = now
        };

    public void Apply(
        string transferState,
        string? externalOrderId,
        string? externalInvoiceId,
        string? externalInvoiceNumber,
        string? externalStatusCode,
        string compensationState,
        DateTime now)
    {
        TransferState = transferState;
        ExternalOrderId = externalOrderId ?? ExternalOrderId;
        ExternalInvoiceId = externalInvoiceId ?? ExternalInvoiceId;
        ExternalInvoiceNumber = externalInvoiceNumber ?? ExternalInvoiceNumber;
        ExternalStatusCode = externalStatusCode ?? ExternalStatusCode;
        if (CompensationState == "None")
        {
            CompensationState = compensationState;
        }

        UpdatedAtUtc = now;
    }
}
