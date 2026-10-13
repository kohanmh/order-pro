namespace OrderPro.Modules.Ordering.Application.Admin;

internal static class AdminPaging
{
    public static (int Page, int PageSize) Normalize(int? page, int? pageSize)
    {
        int resolvedPage = page is null or < 1 ? 1 : page.Value;
        int resolvedSize = pageSize is null or < 1 ? 25 : pageSize.Value;
        if (resolvedSize > 100)
        {
            resolvedSize = 100;
        }

        return (resolvedPage, resolvedSize);
    }
}
