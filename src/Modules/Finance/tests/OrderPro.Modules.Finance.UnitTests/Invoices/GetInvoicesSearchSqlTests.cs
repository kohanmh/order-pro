using OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoices;

namespace OrderPro.Modules.Finance.UnitTests.Invoices;

public sealed class GetInvoicesSearchSqlTests
{
    [Fact]
    public void Query_contract_exposes_SearchTerm()
    {
        Assert.Contains(
            nameof(GetInvoicesQuery.SearchTerm),
            typeof(GetInvoicesQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Invoice_list_search_matches_number_and_name_snapshots()
    {
        string source = HandlerSource();

        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("[InvoiceNumber] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("[CustomerNameSnapshot] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("[StoreNameSnapshot] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("[VendorNameSnapshot] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
    }

    private static string HandlerSource()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Finance",
                "src",
                "OrderPro.Modules.Finance.Application",
                "Invoices",
                "Queries",
                "GetInvoices",
                "GetInvoicesQueryHandler.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate) + File.ReadAllText(Path.Combine(dir.FullName, "src", "Modules", "Finance", "src", "OrderPro.Modules.Finance.Infrastructure", "Invoices", "Queries", "GetInvoicesReadRepository.cs"));
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("GetInvoicesQueryHandler.cs not found from test output directory.");
    }
}
