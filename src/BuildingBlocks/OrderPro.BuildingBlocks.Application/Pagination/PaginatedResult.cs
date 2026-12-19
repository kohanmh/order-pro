namespace OrderPro.BuildingBlocks.Application.Pagination;

public class PaginatedResult<T>
{
    public PaginatedResult(List<T> items, int page, int pageSize, int totalCount)
    {
        Items = items;
        Page = page;
        PageSize = pageSize;
        TotalCount = totalCount;
    }
    public List<T> Items { get; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public bool HasNextPage => (long)Page * PageSize < TotalCount;
    public bool HasPreviousPage => Page > 1;
}
