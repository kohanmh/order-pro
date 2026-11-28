using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Wallets;

internal static class WalletGetOrCreate
{
    public static Task<Result<Wallet>> ExecuteAsync(
        IWalletRepository wallets,
        IWalletLedgerRepository ledgers,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid customerId,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async ct =>
            {
                Wallet? existing = await wallets.GetByCustomerIdAsync(customerId, ct);
                if (existing is not null)
                {
                    return Result.Success(existing);
                }

                Result<Wallet> opened = Wallet.Open(customerId, 0);
                if (opened.IsFailure)
                {
                    return opened;
                }

                Wallet wallet = opened.Value;
                string key = $"wallet-open:{customerId:N}";
                WalletLedger? ledgerExisting = await ledgers.GetByIdempotencyKeyAsync(key, ct);
                if (ledgerExisting is not null)
                {
                    Wallet? raced = await wallets.GetByCustomerIdAsync(customerId, ct);
                    return raced is null
                        ? Result.Failure<Wallet>(WalletErrors.WriteConflict)
                        : Result.Success(raced);
                }

                Result<WalletLedger> ledger = WalletLedger.Record(
                    customerId,
                    Guid.Empty,
                    WalletOperationType.WalletOpened,
                    0,
                    key,
                    clock.UtcNow);
                if (ledger.IsFailure)
                {
                    return Result.Failure<Wallet>(ledger.Error);
                }

                wallets.Insert(wallet);
                ledgers.Insert(ledger.Value);
                Result save = await unitOfWork.SaveAsync(
                    WalletErrors.WriteConflict,
                    WalletErrors.WriteConflict,
                    ct);
                return save.IsFailure ? Result.Failure<Wallet>(save.Error) : Result.Success(wallet);
            },
            WalletErrors.WriteConflict,
            WalletErrors.WriteConflict,
            cancellationToken);
}
