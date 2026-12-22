using OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayments;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class AdminPaymentsLedgerSearchSqlTests
{
    [Fact]
    public void Payments_and_wallet_ledger_queries_expose_SearchTerm()
    {
        Assert.Contains(
            nameof(GetPaymentsQuery.SearchTerm),
            typeof(GetPaymentsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(GetWalletLedgerQuery.SearchTerm),
            typeof(GetWalletLedgerQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Payments_search_keeps_invoice_type_and_cursor_filters()
    {
        string source = HandlerSource(
            "Invoices",
            "Queries",
            "GetPayments",
            "GetPaymentsQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(i.[InvoiceNumber], '') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("p.[Reference] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("p.[Id] > @After", source, StringComparison.Ordinal);
        Assert.Contains("@Type IS NULL OR p.[Type] = @Type", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Wallet_ledger_search_keeps_customer_filter_and_shared_count()
    {
        string source = HandlerSource(
            "Wallets",
            "Queries",
            "GetWalletLedger",
            "GetWalletLedgerQueryHandler.cs");
        Assert.Contains("Operation LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@CustomerId IS NULL OR CustomerId = @CustomerId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY OccurredAtUtc DESC, Id DESC", source, StringComparison.Ordinal);
    }

    private static string HandlerSource(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Finance", "src", "OrderPro.Modules.Finance.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
