using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain;

public enum MemoryCategory
{
    OrderSchedule = 1,
    PreferredBrand = 2,
    AvoidedBrand = 3,
    PreferredProduct = 4,
    Packaging = 5,
    Delivery = 6
}
