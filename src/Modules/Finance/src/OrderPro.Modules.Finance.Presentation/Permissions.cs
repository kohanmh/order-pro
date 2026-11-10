namespace OrderPro.Modules.Finance.Presentation;

internal static class Permissions
{
    /// <summary>Read invoices, payments, credit notes, wallets, and related documents.</summary>
    internal const string Read = "invoices:read";

    /// <summary>Coarse finance mutation policy (legacy + Super User grant).</summary>
    internal const string Write = "finance:write";

    internal const string PaymentsWrite = "finance-payments:write";
    internal const string ReversalsWrite = "finance-reversals:write";
    internal const string CreditsWrite = "finance-credits:write";
    internal const string WalletsWrite = "finance-wallets:write";
    internal const string TopUpsReview = "finance-topups:review";
    internal const string CreditNotesWrite = "finance-credit-notes:write";
    internal const string ReconciliationRead = "finance-reconciliation:read";
    internal const string ReconciliationWrite = "finance-reconciliation:write";

    /// <summary>Customer app: wallet/credit view.</summary>
    internal const string CustomerFinanceRead = "customer-finance:read";
    /// <summary>Customer app: top-up and receipt upload.</summary>
    internal const string CustomerFinanceWrite = "customer-finance:write";
}
