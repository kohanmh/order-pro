namespace OrderPro.BuildingBlocks.Application.Pagination;

public static class PagingNormalizer
{
    public static (int Page, int PageSize, string Term) Normalize(
        int page,
        int pageSize,
        string? searchTerm,
        int defaultPageSize = 10)
    {
        int normalizedPage = page < 1 ? 1 : page;
        int normalizedSize = pageSize < 1 ? defaultPageSize : pageSize;
        if (normalizedSize > 100)
        {
            normalizedSize = 100;
        }

        string term = (searchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        return (normalizedPage, normalizedSize, term);
    }
}