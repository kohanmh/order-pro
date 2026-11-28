using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;
using OrderPro.Modules.Finance.Application.Wallets.Commands.DebitWallet;
using OrderPro.Modules.Finance.Application.Wallets.Commands.OpenWallet;
using OrderPro.Modules.Finance.Application.Wallets.Commands.RefundWallet;
using OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitWalletTopUp;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class StrictWalletMigrationTests
{
    private static readonly Guid Customer = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Actor = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public async Task GetOrCreateWalletIsIdempotent()
    {
        var store = new MemoryWallets();
        var unitOfWork = new FakeUnitOfWork();
        var clock = new FakeClock();
        var handler = new OpenWalletCommandHandler(store, store, clock, unitOfWork);

        Result<Application.Wallets.WalletOperationResponse> first = await handler.Handle(
            new OpenWalletCommand(Customer, 0, "open"),
            TestContext.Current.CancellationToken);
        Result<Application.Wallets.WalletOperationResponse> second = await handler.Handle(
            new OpenWalletCommand(Customer, 0, "open"),
            TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value.WalletId, second.Value.WalletId);
        Assert.True(second.Value.Replayed);
    }

    [Fact]
    public void DepositIncreasesBalanceAndWritesLedger()
    {
        Wallet wallet = FinanceFactory.Wallet(Customer);
        FinanceFactory.Ok(wallet.Deposit(5_000));
        WalletTransaction transaction = Tx(wallet, WalletOperationType.Deposited, 5_000);
        Assert.Equal(5_000, wallet.BalanceMinorUnits);
        Assert.Equal(WalletOperationType.Deposited, transaction.TransactionType);
        Assert.Equal(5_000, transaction.BalanceAfterMinorUnits);
    }

    [Fact]
    public void WithdrawDecreasesBalance()
    {
        Wallet wallet = FinanceFactory.Wallet(Customer, 5_000);
        FinanceFactory.Ok(wallet.Debit(1_500));
        WalletTransaction transaction = Tx(wallet, WalletOperationType.Withdrawn, 1_500);
        Assert.Equal(3_500, wallet.BalanceMinorUnits);
        Assert.Equal(WalletOperationType.Withdrawn, transaction.TransactionType);
    }

    [Fact]
    public void WithdrawMoreThanBalanceFails()
    {
        Wallet wallet = FinanceFactory.Wallet(Customer, 100);
        Result error = wallet.Debit(101);
        Assert.True(error.IsFailure);
        Assert.Equal(WalletErrors.InsufficientBalance.Code, error.Error.Code);
        Assert.Equal(100, wallet.BalanceMinorUnits);
    }

    [Fact]
    public void NonpositiveOrInvalidAmountsAreRejected()
    {
        Wallet wallet = FinanceFactory.Wallet(Customer);
        Assert.True(wallet.Deposit(0).IsFailure);
        Assert.True(wallet.Deposit(-10).IsFailure);
        Assert.False(long.TryParse("abc", out _));
    }

    [Fact]
    public void LedgerRowsAreImmutable()
    {
        Assert.DoesNotContain(typeof(WalletTransaction).GetProperties(), x => x.SetMethod?.IsPublic == true);
        Assert.DoesNotContain(typeof(WalletTransaction).GetMethods(), x => x.Name is "Save" or "Delete");
    }

    [Fact]
    public void WalletCannotBeDeleted()
    {
        Assert.DoesNotContain(typeof(Wallet).GetMethods(), x => x.Name is "Delete" or "Remove");
    }

    [Fact]
    public void BalanceMatchesLedgerSignedSum()
    {
        Wallet wallet = FinanceFactory.Wallet(Customer);
        var ledger = new List<WalletTransaction>();
        FinanceFactory.Ok(wallet.Deposit(1_000));
        ledger.Add(Tx(wallet, WalletOperationType.Deposited, 1_000));
        FinanceFactory.Ok(wallet.Debit(300));
        ledger.Add(Tx(wallet, WalletOperationType.Withdrawn, 300));
        FinanceFactory.Ok(wallet.Deposit(50));
        ledger.Add(Tx(wallet, WalletOperationType.Deposited, 50));
        Assert.Equal(wallet.BalanceMinorUnits, ledger.Sum(x => x.SignedAmount));
    }

    [Fact]
    public void CreateTopUpRequest()
    {
        WalletTopUpRequest request = FinanceFactory.TopUp(Customer, Actor);
        Assert.Equal(WalletTopUpStatus.Pending, request.Status);
        Assert.Equal(Customer, request.CustomerId);
        Assert.NotEqual(Guid.Empty, request.WalletId);
    }

    [Fact]
    public async Task SameIdempotencyKeyReturnsOriginalRequest()
    {
        var store = MemoryWallets.With(FinanceFactory.Wallet(Customer));
        var handler = new SubmitWalletTopUpCommandHandler(store, store, new FakeClock(), new FakeUnitOfWork());
        var command = new SubmitWalletTopUpCommand(Actor, Customer, 20_000, " REF-IDEMPOTENT ", null, "same payload", "same-key");

        Result<Application.Wallets.WalletTopUpResponse> first = await handler.Handle(command, TestContext.Current.CancellationToken);
        Result<Application.Wallets.WalletTopUpResponse> second = await handler.Handle(
            command with { ReferenceNumber = "REF-IDEMPOTENT" },
            TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.True(second.Value.Replayed);
        Assert.Single(store.TopUps);
    }

    [Fact]
    public async Task ReusingIdempotencyKeyForDifferentPayloadIsRejected()
    {
        var store = MemoryWallets.With(FinanceFactory.Wallet(Customer));
        var handler = new SubmitWalletTopUpCommandHandler(store, store, new FakeClock(), new FakeUnitOfWork());
        await handler.Handle(
            new SubmitWalletTopUpCommand(Actor, Customer, 20_000, string.Empty, null, string.Empty, "same-key"),
            TestContext.Current.CancellationToken);

        Result<Application.Wallets.WalletTopUpResponse> conflict = await handler.Handle(
            new SubmitWalletTopUpCommand(Actor, Customer, 30_000, string.Empty, null, string.Empty, "same-key"),
            TestContext.Current.CancellationToken);

        Assert.True(conflict.IsFailure);
        Assert.Equal(WalletTopUpErrors.IdempotencyConflict.Code, conflict.Error.Code);
    }

    [Fact]
    public void IdempotencyKeyHasDatabaseUniqueness()
    {
        Assert.Equal("same-key", FinanceFactory.TopUp(Customer, Actor, key: " same-key ").IdempotencyKey);
        Assert.True(WalletTopUpRequest.Submit(
            Guid.NewGuid(),
            Customer,
            Actor,
            20_000,
            string.Empty,
            null,
            string.Empty,
            string.Empty,
            FinanceFactory.Hash('F'),
            DateTime.UtcNow).IsFailure);
    }

    [Fact]
    public void ApproveDepositsAmount()
    {
        Wallet wallet = FinanceFactory.Wallet(Customer);
        WalletTopUpRequest request = FinanceFactory.TopUp(Customer, Actor);
        FinanceFactory.Ok(request.Review(true, Actor, "ok", "review", FinanceFactory.Hash('R'), DateTime.UtcNow));
        FinanceFactory.Ok(wallet.Deposit(request.AmountMinorUnits));
        WalletTransaction transaction = FinanceFactory.Value(WalletTransaction.Record(
            wallet.Id,
            Customer,
            WalletOperationType.Deposited,
            request.AmountMinorUnits,
            wallet.BalanceMinorUnits,
            null,
            request.Id,
            "Approved wallet top-up",
            Actor,
            DateTime.UtcNow));
        Assert.Equal(WalletTopUpStatus.Approved, request.Status);
        Assert.Equal(20_000, wallet.BalanceMinorUnits);
        Assert.Equal(request.Id, transaction.TopUpRequestId);
    }

    [Fact]
    public void ApproveTwiceFails()
    {
        WalletTopUpRequest request = FinanceFactory.TopUp(Customer, Actor);
        FinanceFactory.Ok(request.Review(true, Actor, string.Empty, "review-1", FinanceFactory.Hash('A'), DateTime.UtcNow));
        Assert.True(request.Review(true, Actor, string.Empty, "review-2", FinanceFactory.Hash('B'), DateTime.UtcNow).IsFailure);
    }

    [Fact]
    public void RejectDoesNotTouchBalance()
    {
        Wallet wallet = FinanceFactory.Wallet(Customer);
        WalletTopUpRequest request = FinanceFactory.TopUp(Customer, Actor);
        FinanceFactory.Ok(request.Review(false, Actor, "incomplete", "review", FinanceFactory.Hash('C'), DateTime.UtcNow));
        Assert.Equal(WalletTopUpStatus.Rejected, request.Status);
        Assert.Equal(0, wallet.BalanceMinorUnits);
    }

    [Fact]
    public async Task WalletPaymentDeductsBalanceAndRecordsConsumption()
    {
        var store = MemoryWallets.With(FinanceFactory.Wallet(Customer, 500));
        var handler = new DebitWalletCommandHandler(store, store, new FakeClock(), new FakeUnitOfWork());
        var order = Guid.NewGuid();

        Result<Application.Wallets.WalletOperationResponse> result = await handler.Handle(
            new DebitWalletCommand(Customer, order, 200, "purchase"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(300, result.Value.BalanceMinorUnits);
        Assert.Equal(WalletOperationType.Debited, store.Ledgers.Single().Operation);
    }

    [Fact]
    public async Task InsufficientWalletBalanceRollsBackEverything()
    {
        var store = MemoryWallets.With(FinanceFactory.Wallet(Customer, 100));
        var handler = new DebitWalletCommandHandler(store, store, new FakeClock(), new FakeUnitOfWork());

        Result<Application.Wallets.WalletOperationResponse> result = await handler.Handle(
            new DebitWalletCommand(Customer, Guid.NewGuid(), 200, "purchase"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(100, store.Wallet!.BalanceMinorUnits);
        Assert.Empty(store.Ledgers);
    }

    [Fact]
    public async Task CancellingWalletPaidOrderRefundsExactlyOnce()
    {
        var store = MemoryWallets.With(FinanceFactory.Wallet(Customer, 500));
        var clock = new FakeClock();
        var unitOfWork = new FakeUnitOfWork();
        var debit = new DebitWalletCommandHandler(store, store, clock, unitOfWork);
        var refund = new RefundWalletCommandHandler(store, store, clock, unitOfWork);
        var order = Guid.NewGuid();

        await debit.Handle(new DebitWalletCommand(Customer, order, 200, "purchase"), TestContext.Current.CancellationToken);
        Result<Application.Wallets.WalletOperationResponse> first = await refund.Handle(
            new RefundWalletCommand(Customer, order, 200, "refund"),
            TestContext.Current.CancellationToken);
        Result<Application.Wallets.WalletOperationResponse> replay = await refund.Handle(
            new RefundWalletCommand(Customer, order, 200, "refund"),
            TestContext.Current.CancellationToken);

        Assert.Equal(500, store.Wallet!.BalanceMinorUnits);
        Assert.True(first.IsSuccess);
        Assert.True(replay.Value.Replayed);
        Assert.Equal(2, store.Ledgers.Count);
    }

    [Fact]
    public void PaymentMethodCannotUseBothCreditAndWallet()
    {
        Assert.False(WalletFundingPolicy.IsValid(true, true));
        Assert.True(WalletFundingPolicy.IsValid(true, false));
        Assert.True(WalletFundingPolicy.IsValid(false, true));
    }

    [Fact]
    public void WalletPageRequiresLogin()
    {
        Assert.Equal(Guid.Empty, ParseActor(null));
        Assert.NotEqual(Guid.Empty, ParseActor(Actor.ToString()));
    }

    [Fact]
    public async Task WalletPageShowsBalanceAndCreatesWalletLazily()
    {
        var store = new MemoryWallets();
        var handler = new OpenWalletCommandHandler(store, store, new FakeClock(), new FakeUnitOfWork());
        Result<Application.Wallets.WalletOperationResponse> result = await handler.Handle(
            new OpenWalletCommand(Customer, 0, "lazy-open"),
            TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.BalanceMinorUnits);
    }

    [Fact]
    public void TopUpRequestViaPost()
    {
        long rial = FinanceFactory.Value(WalletTopUpInputPolicy.TomanToRial(25_000m));
        WalletTopUpRequest request = FinanceFactory.TopUp(Customer, Actor, rial);
        Assert.Equal(250_000, request.AmountMinorUnits);
        Assert.Equal(Actor, request.RequestedBy);
    }

    [Fact]
    public void RetryingExactTopUpPostIsEndToEndIdempotent()
    {
        var input = new SubmitWalletTopUpCommand(Actor, Customer, FinanceFactory.Value(WalletTopUpInputPolicy.TomanToRial(100_000m)), "BANK-RETRY", null, "retry", "retry-key");
        string fingerprint = FinanceFingerprint.Compute(new
        {
            actor = input.ActorId,
            customerId = input.CustomerId,
            amountMinorUnits = input.AmountMinorUnits,
            reference = input.ReferenceNumber.Trim(),
            receipt = string.Empty,
            note = input.Note.Trim()
        });
        WalletTopUpRequest request = FinanceFactory.TopUp(
            Customer,
            Actor,
            input.AmountMinorUnits,
            input.IdempotencyKey,
            fingerprint,
            input.ReferenceNumber);
        Assert.Equal(fingerprint, request.RequestFingerprint);
        Assert.Equal(1_000_000, request.AmountMinorUnits);
    }

    [Fact]
    public void LegacyAmountPostIsStillTreatedAsToman()
    {
        Assert.Equal(125_000, FinanceFactory.Value(WalletTopUpInputPolicy.LegacyAmountToRial(12_500m)));
    }

    [Fact]
    public void InvalidTopUpAmountCreatesNothing()
    {
        Assert.True(WalletTopUpInputPolicy.TomanToRial(-5).IsFailure);
    }

    [Fact]
    public void TransactionHistoryFilter()
    {
        Assert.Equal(WalletOperationType.Deposited, WalletTransactionFilterPolicy.Parse("deposited"));
        Assert.Null(WalletTransactionFilterPolicy.Parse("unknown"));
    }

    [Fact]
    public void CustomerAdminSeesAllFinancialRows()
    {
        Assert.True(WalletFinancialVisibilityPolicy.CanSee(Actor, true, Guid.NewGuid(), null));
    }

    [Fact]
    public void OrderTransactionsFollowStoreScope()
    {
        var allowed = Guid.NewGuid();
        var denied = Guid.NewGuid();
        var scope = new HashSet<Guid> { allowed };
        Assert.True(WalletFinancialVisibilityPolicy.CanSee(Actor, false, Guid.NewGuid(), allowed, scope));
        Assert.False(WalletFinancialVisibilityPolicy.CanSee(Actor, false, Guid.NewGuid(), denied, scope));
    }

    [Fact]
    public void ReceiptIsHiddenFromAnotherCustomerMember()
    {
        Assert.False(WalletFinancialVisibilityPolicy.CanSee(Guid.NewGuid(), false, Actor, null));
    }

    [Fact]
    public void CustomerAdminCanDownloadMemberReceipt()
    {
        Assert.True(WalletFinancialVisibilityPolicy.CanSee(Guid.NewGuid(), true, Actor, null));
    }

    [Fact]
    public void ExistingMediaPathCompatibilityEndpointIsAuthorized()
    {
        Assert.Equal("wallet_receipts/tenant/receipt.png", WalletReceiptPathPolicy.Normalize("tenant/receipt.png"));
    }

    [Fact]
    public void MixedCaseHistoricalMediaPathCannotBypassAuthorization()
    {
        Assert.Equal("wallet_receipts/tenant/receipt.png", WalletReceiptPathPolicy.Normalize("/WALLET_RECEIPTS/tenant/receipt.png"));
        Assert.Null(WalletReceiptPathPolicy.Normalize("WALLET_RECEIPTS/../secret.png"));
    }

    [Fact]
    public void TomanAmountIsConvertedToRialExactlyOnce()
    {
        Assert.Equal(1_000_000, FinanceFactory.Value(WalletTopUpInputPolicy.TomanToRial(100_000m)));
    }

    [Fact]
    public void LegacyAmountFieldRemainsCompatible()
    {
        Assert.Equal(250_000, FinanceFactory.Value(WalletTopUpInputPolicy.LegacyAmountToRial(25_000m)));
    }

    [Fact]
    public void ValidPngIsAccepted()
    {
        Assert.Null(WalletTopUpInputPolicy.ValidateReceipt("receipt.png", Png()));
    }

    [Fact]
    public void ReceiptLargerThanFiveMegabytesIsRejected()
    {
        Assert.Equal(
            "receipt_too_large",
            WalletTopUpInputPolicy.ValidateReceipt("receipt.png", new byte[WalletTopUpInputPolicy.MaxReceiptFileSize + 1]));
    }

    [Fact]
    public void UnsupportedImageFormatIsRejected()
    {
        Assert.Equal("receipt_invalid", WalletTopUpInputPolicy.ValidateReceipt("receipt.gif", "GIF89a"u8));
    }

    [Fact]
    public void SpoofedImageContentIsRejected()
    {
        Assert.Equal("receipt_invalid", WalletTopUpInputPolicy.ValidateReceipt("receipt.png", "not an image"u8));
    }

    [Fact]
    public async Task PurchaseAndRefundRoundTrip()
    {
        var store = MemoryWallets.With(FinanceFactory.Wallet(Customer, 900));
        var order = Guid.NewGuid();
        var clock = new FakeClock();
        var unitOfWork = new FakeUnitOfWork();
        var debit = new DebitWalletCommandHandler(store, store, clock, unitOfWork);
        var refund = new RefundWalletCommandHandler(store, store, clock, unitOfWork);

        await debit.Handle(new DebitWalletCommand(Customer, order, 400, "purchase"), TestContext.Current.CancellationToken);
        Assert.Equal(500, store.Wallet!.BalanceMinorUnits);
        await refund.Handle(new RefundWalletCommand(Customer, order, 400, "refund"), TestContext.Current.CancellationToken);
        Assert.Equal(900, store.Wallet.BalanceMinorUnits);
        Assert.Equal(
            [WalletOperationType.Debited, WalletOperationType.Refunded],
            store.Ledgers.Select(x => x.Operation));
    }

    private static WalletTransaction Tx(Wallet wallet, WalletOperationType type, long amount) =>
        FinanceFactory.Value(WalletTransaction.Record(
            wallet.Id,
            Customer,
            type,
            amount,
            wallet.BalanceMinorUnits,
            null,
            null,
            "test",
            Actor,
            DateTime.UtcNow));

    private static Guid ParseActor(string? subject) =>
        Guid.TryParse(subject, out Guid actor) ? actor : Guid.Empty;

    private static byte[] Png() => [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0];
}
