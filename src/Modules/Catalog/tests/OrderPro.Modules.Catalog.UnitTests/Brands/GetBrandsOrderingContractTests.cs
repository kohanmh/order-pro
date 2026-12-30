namespace OrderPro.Modules.Catalog.UnitTests.Brands;

public sealed class GetBrandsOrderingContractTests
{
    [Fact]
    public void Public_brands_sql_orders_favourite_priority_name_id_and_keeps_active_only()
    {
        string source = File.ReadAllText(RepositoryPath());

        Assert.Contains(
            "ORDER BY b.[IsFavourite] DESC, b.[Priority] ASC, b.[Name] ASC, b.[Id] ASC",
            source,
            StringComparison.Ordinal);
        Assert.Contains("b.IsActive = 1", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Admin_brands_sql_orders_by_name_then_id()
    {
        string source = File.ReadAllText(RepositoryPath());

        Assert.Contains("ORDER BY b.[Name] ASC, b.[Id] ASC", source, StringComparison.Ordinal);
    }

    private static string RepositoryPath()
    {
        string root = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src",
            "OrderPro.Modules.Catalog.Infrastructure"));
        return Path.Combine(root, "Brands", "Queries", "BrandQueryRepository.cs");
    }
}
