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
                string handler = File.ReadAllText(candidate);
                string infrastructure = Path.Combine(dir.FullName, "src", "Modules", "Customers", "src",
                    "OrderPro.Modules.Customers.Infrastructure");
                string[] repositoryNames = relativeParts[^1] switch
                {
                    "GetCitiesQueryHandler.cs" or "GetProvincesQueryHandler.cs" => ["GeographyQueryRepository.cs"],
                    "GetAdminStoreVendorBranchesQueryHandler.cs" => ["StoreVendorQueryRepository.cs"],
                    "GetAccessibleStoresQueryHandler.cs" or "GetStoreAccessGrantsQueryHandler.cs" => ["AccessQueryRepository.cs"],
                    "GetAllCustomerCategoriesQueryHandler.cs" or "GetAllStoreCategoriesQueryHandler.cs" => ["CategoryQueryRepository.cs"],
                    "GetCustomerCategoriesQueryHandler.cs" or "GetStoreCategoriesQueryHandler.cs" when relativeParts.Contains("List") => ["CategoryQueryRepository.cs"],
                    _ when relativeParts[0] == "Stores" || relativeParts[^1] == "GetCustomerStoresQueryHandler.cs" => ["StoreQueryRepository.cs"],
                    _ => ["CustomerQueryRepository.cs"]
                };
                string persistence = string.Join(Environment.NewLine, repositoryNames.Select(name =>
                    File.ReadAllText(Directory.EnumerateFiles(infrastructure, name, SearchOption.AllDirectories).Single())));
                if (relativeParts[^1] == "GetAccessibleStoresQueryHandler.cs")
                {
                    handler += File.ReadAllText(Path.Combine(dir.FullName, "src", "Modules", "Customers", "src",
                        "OrderPro.Modules.Customers.Application", "Customers", "Queries", "Access", "StoreOrderableAccess.cs"));
                }

                int queryStart = persistence.IndexOf("public Task<IReadOnlyList<Guid>> Search", StringComparison.Ordinal);
                return handler + Environment.NewLine + persistence[queryStart..];
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
