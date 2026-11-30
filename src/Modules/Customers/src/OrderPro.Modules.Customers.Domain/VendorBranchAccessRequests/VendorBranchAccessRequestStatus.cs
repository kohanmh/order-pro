namespace OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

// Enum برای وضعیت‌ها (مطابق با مقادیر 0 تا 3 در SQL)
public enum VendorBranchAccessRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Cancelled = 3
}
