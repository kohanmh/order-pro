namespace OrderPro.Modules.Engagement.Domain.Discounts;

public enum PromotionValueKind
{
    Fixed = 1,
    Percent = 2
}

public enum ReservationState
{
    Reserved = 1,
    Committed = 2,
    Released = 3
}

public enum DiscountCategory
{
    Product,
    Cart,
    Payment,
    Combo,
    Volume
}

public enum DiscountQuantityUnit
{
    Piece,
    Carton
}

public enum DiscountReservationState
{
    Reserved,
    Committed,
    Released
}
