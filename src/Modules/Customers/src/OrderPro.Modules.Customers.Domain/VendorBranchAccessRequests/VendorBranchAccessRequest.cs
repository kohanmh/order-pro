namespace OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

public sealed class VendorBranchAccessRequest : AggregateRoot
{
    private VendorBranchAccessRequest()
    {
    }

    private VendorBranchAccessRequest(
        Guid id,
        Guid requestedByUserId,
        Guid customerId,
        Guid storeId,
        Guid vendorId,
        Guid vendorBranchId,
        Guid? requestedFromProductId,
        Guid? requestedFromVendorProductId,
        string? tag,
        DateTime now) : base(id)
    {
        RequestedByUserId = requestedByUserId;
        CustomerId = customerId;
        StoreId = storeId;
        VendorId = vendorId;
        VendorBranchId = vendorBranchId;
        RequestedFromProductId = requestedFromProductId;
        RequestedFromVendorProductId = requestedFromVendorProductId;
        Tag = tag;
        Status = VendorBranchAccessRequestStatus.Pending;
        RequestedAtUtc = now;
        CreatedAtUtc = now;
    }

    public Guid RequestedByUserId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid StoreId { get; private set; }

    public Guid VendorId { get; private set; }
    public Guid VendorBranchId { get; private set; }

    public Guid? RequestedFromProductId { get; private set; }
    public Guid? RequestedFromVendorProductId { get; private set; }

    public VendorBranchAccessRequestStatus Status { get; private set; }
    public string? Tag { get; private set; }

    public DateTime RequestedAtUtc { get; private set; }

    public Guid? ReviewedByUserId { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ReviewNote { get; private set; }

    public Guid? ApprovedStoreVendorBranchId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<VendorBranchAccessRequest> Create(
        Guid requestedByUserId,
        Guid customerId,
        Guid storeId,
        Guid vendorId,
        Guid vendorBranchId,
        Guid? requestedFromProductId,
        Guid? requestedFromVendorProductId,
        string? tag,
        DateTime now)
    {
        if (requestedByUserId == Guid.Empty ||
            customerId == Guid.Empty ||
            storeId == Guid.Empty ||
            vendorId == Guid.Empty ||
            vendorBranchId == Guid.Empty)
        {
            return Result.Failure<VendorBranchAccessRequest>(VendorBranchAccessRequestErrors.IdentifiersRequired);
        }

        var request = new VendorBranchAccessRequest(
            Guid.NewGuid(),
            requestedByUserId,
            customerId,
            storeId,
            vendorId,
            vendorBranchId,
            requestedFromProductId,
            requestedFromVendorProductId,
            tag?.Trim(),
            now);

        return request;
    }

    public void Approve(Guid reviewedByUserId, Guid approvedStoreVendorBranchId, string? reviewNote, DateTime now)
    {
        if (Status != VendorBranchAccessRequestStatus.Pending)
        {
            return;
        }

        Status = VendorBranchAccessRequestStatus.Approved;
        ReviewedByUserId = reviewedByUserId;
        ReviewedAtUtc = now;
        ReviewNote = reviewNote?.Trim();
        ApprovedStoreVendorBranchId = approvedStoreVendorBranchId;
        UpdatedAtUtc = now;
    }

    public void Reject(Guid reviewedByUserId, string? reviewNote, DateTime now)
    {
        if (Status != VendorBranchAccessRequestStatus.Pending)
        {
            return;
        }

        Status = VendorBranchAccessRequestStatus.Rejected;
        ReviewedByUserId = reviewedByUserId;
        ReviewedAtUtc = now;
        ReviewNote = reviewNote?.Trim();
        UpdatedAtUtc = now;
    }

    public void Cancel(DateTime now)
    {
        if (Status != VendorBranchAccessRequestStatus.Pending)
        {
            return;
        }

        Status = VendorBranchAccessRequestStatus.Cancelled;
        UpdatedAtUtc = now;
    }
}
