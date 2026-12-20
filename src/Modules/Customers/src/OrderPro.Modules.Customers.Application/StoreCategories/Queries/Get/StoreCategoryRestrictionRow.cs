using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.Get;

internal sealed record StoreCategoryRestrictionRow(string Kind, Guid MethodId);
