namespace OrderPro.Modules.Finance.Domain.WalletTopUpRequests;

public interface IWalletTopUpCommandRepository : IGenericCommandRepository<WalletTopUpRequest, Guid>
{
    Task<WalletTopUpRequest?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(WalletTopUpRequest request, byte[] rowVersion);
}
