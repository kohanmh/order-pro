namespace OrderPro.Modules.Customers.UnitTests;

public sealed class SearchIdsSqlTests
{
    [Fact]
    public void Customer_id_search_matches_displayed_name_and_id()
    {
        string source = Source(
            "Customers",
            "Queries",
            "SearchCustomerIds",
            "SearchCustomerIdsQueryHandler.cs");

        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.[Code]) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (200)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("[customers].Stores", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Store_id_search_matches_displayed_name_and_id()
    {
        string source = Source(
            "Stores",
            "Queries",
            "SearchStoreIds",
            "SearchStoreIdsQueryHandler.cs");

        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(s.[Name]) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(s.[Code]) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(s.[Phone], N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), s.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (200)", source, StringComparison.Ordinal);
    }

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Customers", "src", "OrderPro.Modules.Customers.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
