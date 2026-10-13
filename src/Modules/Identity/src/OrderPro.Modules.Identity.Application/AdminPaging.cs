namespace OrderPro.Modules.Identity.Application;

internal static class AdminPaging
{
    public static (int Page, int PageSize, string SearchTerm) Normalize(int page, int pageSize, string? searchTerm)
    {
        int normalizedPage = page < 1 ? 1 : page;
        int normalizedSize = pageSize < 1 ? 10 : Math.Min(pageSize, 100);
        string term = (searchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        return (normalizedPage, normalizedSize, term);
    }
}
