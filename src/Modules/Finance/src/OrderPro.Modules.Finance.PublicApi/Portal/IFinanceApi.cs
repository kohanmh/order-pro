using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.PublicApi;

public interface IFinanceApi
{
    /// <summary>
    /// Customer wallet snapshot for in-process callers (Assistant, etc.).
    /// Access is gated by Customers financial membership for <paramref name="userId"/>.
    /// </summary>
    Task<Result<FinanceWalletSnapshot>> GetWalletAsync(
        Guid customerId,
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Customer credit-account snapshot for in-process callers.
    /// Access is gated by Customers financial membership for <paramref name="userId"/>.
    /// </summary>
    Task<Result<FinanceCreditSnapshot>> GetCreditAccountAsync(
        Guid customerId,
        Guid userId,
        CancellationToken cancellationToken = default);
}
