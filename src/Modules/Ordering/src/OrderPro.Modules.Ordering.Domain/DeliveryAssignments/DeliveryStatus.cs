

namespace OrderPro.Modules.Ordering.Domain.DeliveryAssignments;

public enum DeliveryStatus
{
    Assigned = 1,
    Accepted = 2,
    Accept = Accepted,
    Started = 3,
    Start = Started,
    Delivered = 4,
    Deliver = Delivered,
    Failed = 5,
    Fail = Failed
}
