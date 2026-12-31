using OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayments;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;
using OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccounts;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditLedger;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditReservations;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRuns;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;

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
        Assert.Contains(
            nameof(GetWalletsQuery.SearchTerm),
            typeof(GetWalletsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(GetWalletTopUpsQuery.SearchTerm),
            typeof(GetWalletTopUpsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Payments_search_keeps_invoice_type_and_cursor_filters()
    {
        string source = HandlerSource(
            "Invoices",
            "Queries",
            "GetPayments",
            "GetPaymentsQueryHandler.cs", repository: "PaymentQueryRepository.cs");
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
        Assert.Contains("SELECT COUNT(*) {BaseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY OccurredAtUtc DESC, Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Wallets_search_includes_customer_name_ids_before_paging()
    {
        string source = HandlerSource(
            "Wallets",
            "Queries",
            "GetWallets",
            "GetWalletsQueryHandler.cs");
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), w.[CustomerId]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), w.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasCustomerMatch = 1 AND w.[CustomerId] IN @CustomerIds", source, StringComparison.Ordinal);
        Assert.Contains("@CustomerId IS NULL OR w.[CustomerId] = @CustomerId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {BaseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY w.[Id]", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Wallet_topups_search_keeps_status_and_matches_customer_names()
    {
        string source = HandlerSource(
            "Wallets",
            "Queries",
            "GetWalletTopUps",
            "GetWalletTopUpsQueryHandler.cs");
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR Status = @Status", source, StringComparison.Ordinal);
        Assert.Contains("[ReferenceNumber] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("[Status] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL([ReviewNote], N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasCustomerMatch = 1 AND [CustomerId] IN @CustomerIds", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {BaseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY [CreatedAtUtc] DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Credit_and_reconciliation_lists_expose_SearchTerm()
    {
        Assert.Contains(
            nameof(GetCreditNotesQuery.SearchTerm),
            typeof(GetCreditNotesQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(GetCreditAccountsQuery.SearchTerm),
            typeof(GetCreditAccountsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(GetCreditLedgerQuery.SearchTerm),
            typeof(GetCreditLedgerQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(GetCreditReservationsQuery.SearchTerm),
            typeof(GetCreditReservationsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(GetReconciliationRunsQuery.SearchTerm),
            typeof(GetReconciliationRunsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Credit_notes_search_keeps_invoice_filter_and_shared_count()
    {
        string source = HandlerSource("CreditNotes", "Queries", "GetCreditNotes", "GetCreditNotesQueryHandler.cs");
        Assert.Contains("@InvoiceId IS NULL OR cn.OriginalInvoiceId = @InvoiceId", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(i.InvoiceNumber, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(cn.Reason, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {BaseSql}", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Credit_accounts_search_matches_customer_ids_before_cursor_page()
    {
        string source = HandlerSource("Credits", "Queries", "GetCreditAccounts", "GetCreditAccountsQueryHandler.cs");
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("[Id] > @After", source, StringComparison.Ordinal);
        Assert.Contains("@CustomerId IS NULL OR [CustomerId] = @CustomerId", source, StringComparison.Ordinal);
        Assert.Contains("@HasCustomerMatch = 1 AND [CustomerId] IN @CustomerIds", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Credit_ledger_and_reservations_search_keep_existing_filters()
    {
        string ledger = HandlerSource("Credits", "Queries", "GetCreditLedger", "GetCreditLedgerQueryHandler.cs", repository: "CreditHistoryQueryRepository.cs");
        Assert.Contains("[Id] > @After", ledger, StringComparison.Ordinal);
        Assert.Contains("@CustomerId IS NULL OR [CustomerId] = @CustomerId", ledger, StringComparison.Ordinal);
        Assert.Contains("ISNULL([Operation], N'') LIKE N'%' + @Search + N'%'", ledger, StringComparison.Ordinal);

        string reservations = HandlerSource("Credits", "Queries", "GetCreditReservations", "GetCreditReservationsQueryHandler.cs", repository: "CreditHistoryQueryRepository.cs");
        Assert.Contains("[Id] > @After", reservations, StringComparison.Ordinal);
        Assert.Contains("@AccountId IS NULL OR [AccountId] = @AccountId", reservations, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR [Status] = @Status", reservations, StringComparison.Ordinal);
        Assert.Contains("ISNULL([Status], N'') LIKE N'%' + @Search + N'%'", reservations, StringComparison.Ordinal);
    }

    [Fact]
    public void Reconciliation_runs_search_uses_shared_count_and_page()
    {
        string source = HandlerSource(
            "Reconciliation",
            "Queries",
            "GetReconciliationRuns",
            "GetReconciliationRunsQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {BaseSql}", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), [IssueCount]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
    }

    private static string HandlerSource(string area, string queries, string slice, string file, string? repository = null)
    {
        string[] relativeParts = [area, queries, slice, file];
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Finance", "src", "OrderPro.Modules.Finance.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                string handler = File.ReadAllText(candidate);
                repository ??= $"{slice}ReadRepository.cs";
                string repositoryPath = Path.Combine(dir.FullName, "src", "Modules", "Finance", "src",
                    "OrderPro.Modules.Finance.Infrastructure", area, "Queries", repository);
                return handler + File.ReadAllText(repositoryPath);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
