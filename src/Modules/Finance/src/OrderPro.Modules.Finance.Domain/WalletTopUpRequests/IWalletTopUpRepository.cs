namespace OrderPro.Modules.Finance.Domain.WalletTopUpRequests;

public interface IWalletTopUpRepository
{
    Task<WalletTopUpRequest?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<WalletTopUpRequest?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task<WalletTopUpRequest?> GetByReceiptKeyAsync(string receiptObjectKey, CancellationToken cancellationToken = default);

    void Insert(WalletTopUpRequest request);

    void SetOriginalRowVersion(WalletTopUpRequest request, byte[] rowVersion);
}
