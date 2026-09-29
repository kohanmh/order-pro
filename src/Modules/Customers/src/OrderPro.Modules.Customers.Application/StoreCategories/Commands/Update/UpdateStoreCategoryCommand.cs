using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Update;

public sealed record UpdateStoreCategoryCommand(
    Guid Id,
    string Name,
    decimal DiscountPercent,
    bool IsDefault,
    int SortOrder,
    IReadOnlyList<Guid>? AllowedPaymentMethodIds = null,
    IReadOnlyList<Guid>? AllowedDeliveryMethodIds = null) : ICommand;