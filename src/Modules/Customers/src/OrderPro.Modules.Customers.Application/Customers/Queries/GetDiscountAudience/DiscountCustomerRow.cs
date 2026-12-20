using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

internal sealed record DiscountCustomerRow(
    Guid Id,
    string Name,
    bool IsActive,
    bool IsDeleted,
    string Phone,
    string Address,
    string PostalCode,
    string NationalCode,
    string EconomicCode);
