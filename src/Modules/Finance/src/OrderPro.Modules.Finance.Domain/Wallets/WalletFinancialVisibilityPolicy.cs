namespace OrderPro.Modules.Finance.Domain.Wallets;

public static class WalletFinancialVisibilityPolicy
{
    public static bool CanSee(
        Guid actorId,
        bool customerAdmin,
        Guid? createdBy,
        Guid? orderId,
        IReadOnlySet<Guid>? accessibleOrderIds = null) =>
        customerAdmin
        || createdBy == actorId
        || orderId.HasValue && accessibleOrderIds?.Contains(orderId.Value) == true;
}
