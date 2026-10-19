namespace OrderPro.Modules.SalesAi.Domain.Offers;

public enum OfferEventKind
{
    Proposed = 1,
    Accepted = 2,
    Expired = 3,
    ManagerApproved = 4,
    ManagerRejected = 5,
    AppliedToCart = 6,
    Presented = 7,
    PolicyBlocked = 8,
    Created = 9,
    Rejected = 10
}
