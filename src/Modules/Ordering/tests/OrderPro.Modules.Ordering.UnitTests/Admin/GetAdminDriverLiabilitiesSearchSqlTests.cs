using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminDriverLiabilities;

namespace OrderPro.Modules.Ordering.UnitTests.Admin;

public sealed class GetAdminDriverLiabilitiesSearchSqlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_empty_and_whitespace_search_normalize_to_no_filter(string? searchTerm)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, searchTerm);
        Assert.Equal(string.Empty, term);
    }

    [Fact]
    public void Query_contract_exposes_SearchTerm()
    {
        Assert.Contains(
            nameof(GetAdminDriverLiabilitiesQuery.SearchTerm),
            typeof(GetAdminDriverLiabilitiesQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Handler_searches_reason_status_note_and_ids_and_keeps_top_250()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), l.Reason) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), l.Status) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("DriverLiabilityStatusesMatching(search)", source, StringComparison.Ordinal);
        Assert.Contains("DriverLiabilityReasonsMatching(search)", source, StringComparison.Ordinal);
        Assert.Contains("@HasStatusMatch = 1 AND l.Status IN @Statuses", source, StringComparison.Ordinal);
        Assert.Contains("@HasReasonMatch = 1 AND l.Reason IN @Reasons", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(l.Note, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (250)", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY l.CreatedAtUtc DESC, l.Id DESC", source, StringComparison.Ordinal);
    }

    private static string HandlerSource() =>
        GetOrderMethodsSearchSqlTests.ReadHandler(
            "Admin",
            "Queries",
            "GetAdminDriverLiabilities",
            "GetAdminDriverLiabilitiesQueryHandler.cs");
}
