using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;

internal sealed record OrderableBranchRow(Guid VendorBranchId, Guid VendorId);
