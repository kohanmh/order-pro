using System.ComponentModel;

namespace OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

// Enum برای وضعیت‌ها (مطابق با مقادیر 0 تا 3 در SQL)
public enum VendorBranchAccessRequestStatus
{
    [Description("در انتظار بررسی")]
    Pending = 0,

    [Description("تأیید شده")]
    Approved = 1,

    [Description("رد شده")]
    Rejected = 2,

    [Description("لغو شده")]
    Cancelled = 3
}
