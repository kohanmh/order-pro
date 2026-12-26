using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminExceptions;

namespace OrderPro.Modules.Ordering.UnitTests.Admin;

public sealed class GetAdminExceptionsSearchSqlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_empty_and_whitespace_search_normalize_to_no_filter(string? searchTerm)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 25, searchTerm);
        Assert.Equal(string.Empty, term);
    }

    [Fact]
    public void Query_contract_exposes_SearchTerm()
    {
        Assert.Contains(
            nameof(GetAdminExceptionsQuery.SearchTerm),
            typeof(GetAdminExceptionsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Count_and_page_share_search_and_sort()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), e.ExceptionType) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), e.Status) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("OrderExceptionStatusesMatching(search)", source, StringComparison.Ordinal);
        Assert.Contains("@HasStatusMatch = 1 AND e.Status IN @Statuses", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(e.Description, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), e.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY e.CreatedAtUtc DESC, e.Id DESC", source, StringComparison.Ordinal);
    }

    private static string HandlerSource() =>
        GetOrderMethodsSearchSqlTests.ReadHandler(
            "Admin",
            "Queries",
            "GetAdminExceptions",
            "GetAdminExceptionsQueryHandler.cs");
}
