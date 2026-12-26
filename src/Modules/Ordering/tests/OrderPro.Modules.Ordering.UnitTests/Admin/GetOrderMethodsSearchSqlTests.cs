using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

namespace OrderPro.Modules.Ordering.UnitTests.Admin;

public sealed class GetOrderMethodsSearchSqlTests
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
            nameof(GetOrderMethodsQuery.SearchTerm),
            typeof(GetOrderMethodsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Handler_searches_code_name_description_and_id()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("m.[Code] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("m.[Name] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(m.[Description], N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), m.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("m.Code LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("m.Name LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(m.Description, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), m.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@ActiveOnly = 0 OR m.[IsActive] = 1", source, StringComparison.Ordinal);
        Assert.Contains("@ActiveOnly = 0 OR m.IsActive = 1", source, StringComparison.Ordinal);
    }

    private static string HandlerSource() =>
        ReadHandler(
            "Methods",
            "Queries",
            "GetOrderMethods",
            "GetOrderMethodsQueryHandler.cs");

    internal static string ReadHandler(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Ordering", "src", "OrderPro.Modules.Ordering.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
