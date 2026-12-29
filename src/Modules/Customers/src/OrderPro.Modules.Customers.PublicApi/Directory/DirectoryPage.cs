namespace OrderPro.Modules.Customers.PublicApi;

public sealed record DirectoryPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
