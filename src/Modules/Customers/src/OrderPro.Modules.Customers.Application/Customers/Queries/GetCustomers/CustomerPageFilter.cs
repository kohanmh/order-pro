namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

public sealed record CustomerPageFilter(
    int Page, int PageSize, string Search, bool? IsActive, Guid? CustomerCategoryId,
    Guid? VendorId, Guid? VendorBranchId, bool IncludeDeleted, string SortKey, bool SortDescending, string Name = "", string Code = "");
