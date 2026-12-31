using System.Linq.Expressions;
using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.UnitTests;

internal sealed class FakeClock : IDateTimeProvider
{
    public DateTime UtcNow { get; set; } = DateTime.UtcNow;
    public DateTime Now => UtcNow;
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.CompletedTask;
    }

    public Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.FromResult(Result.Success());
    }

    public async Task<Result<T>> ExecuteSerializableAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default) =>
        await action(cancellationToken);

    public async Task<Result> ExecuteSerializableAsync(
        Func<CancellationToken, Task<Result>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default) =>
        await action(cancellationToken);
}

internal sealed class MemoryWallets :
    IWalletCommandRepository,
    IWalletLedgerCommandRepository,
    IWalletTopUpCommandRepository,
    IWalletTransactionCommandRepository
{
    Task<bool> IGenericCommandRepository<Wallet, Guid>.ExistsAsync(Expression<Func<Wallet, bool>> predicate, CancellationToken cancellationToken) =>
        Task.FromResult(Wallet is { } row && predicate.Compile()(row));
    void IGenericCommandRepository<Wallet, Guid>.Delete(Wallet entity) => throw new NotSupportedException();

    Task<bool> IGenericCommandRepository<WalletLedger, Guid>.ExistsAsync(Expression<Func<WalletLedger, bool>> predicate, CancellationToken cancellationToken) =>
        Task.FromResult(Ledgers.Any(predicate.Compile()));
    void IGenericCommandRepository<WalletLedger, Guid>.Delete(WalletLedger entity) => throw new NotSupportedException();
    Task<WalletLedger?> IGenericCommandRepository<WalletLedger, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Ledgers.SingleOrDefault(row => row.Id == id));

    Task<bool> IGenericCommandRepository<WalletTopUpRequest, Guid>.ExistsAsync(Expression<Func<WalletTopUpRequest, bool>> predicate, CancellationToken cancellationToken) =>
        Task.FromResult(TopUps.Any(predicate.Compile()));
    void IGenericCommandRepository<WalletTopUpRequest, Guid>.Delete(WalletTopUpRequest entity) => throw new NotSupportedException();

    Task<bool> IGenericCommandRepository<WalletTransaction, Guid>.ExistsAsync(Expression<Func<WalletTransaction, bool>> predicate, CancellationToken cancellationToken) =>
        Task.FromResult(Transactions.Any(predicate.Compile()));
    void IGenericCommandRepository<WalletTransaction, Guid>.Delete(WalletTransaction entity) => throw new NotSupportedException();
    Task<WalletTransaction?> IGenericCommandRepository<WalletTransaction, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Transactions.SingleOrDefault(row => row.Id == id));

    public Wallet? Wallet { get; set; }
    public List<WalletLedger> Ledgers { get; } = [];
    public List<WalletTopUpRequest> TopUps { get; } = [];
    public List<WalletTransaction> Transactions { get; } = [];

    public static MemoryWallets With(Wallet wallet) => new() { Wallet = wallet };

    Task<Wallet?> IGenericCommandRepository<Wallet, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Wallet is { } wallet && wallet.Id == id ? wallet : null);

    public Task<Wallet?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Wallet is { } wallet && wallet.CustomerId == customerId ? wallet : null);

    public Task<Wallet?> LockByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default) =>
        GetByCustomerIdAsync(customerId, cancellationToken);

    public void Add(Wallet wallet) => Wallet = wallet;

    public void SetOriginalRowVersion(Wallet wallet, byte[] rowVersion)
    {
    }

    Task<WalletLedger?> IWalletLedgerCommandRepository.GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(Ledgers.SingleOrDefault(x => x.IdempotencyKey == idempotencyKey));

    public void Add(WalletLedger ledger) => Ledgers.Add(ledger);

    Task<WalletTopUpRequest?> IGenericCommandRepository<WalletTopUpRequest, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(TopUps.SingleOrDefault(x => x.Id == id));

    Task<WalletTopUpRequest?> IWalletTopUpCommandRepository.GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(TopUps.SingleOrDefault(x => x.IdempotencyKey == idempotencyKey));

    public void Add(WalletTopUpRequest request) => TopUps.Add(request);

    public void SetOriginalRowVersion(WalletTopUpRequest request, byte[] rowVersion)
    {
    }

    public void Add(WalletTransaction transaction) => Transactions.Add(transaction);
}

internal sealed class MemoryInvoices : IInvoiceCommandRepository, IPaymentEntryCommandRepository
{
    Task<bool> IGenericCommandRepository<Invoice, Guid>.ExistsAsync(Expression<Func<Invoice, bool>> predicate, CancellationToken cancellationToken) =>
        Task.FromResult(Invoice is { } row && predicate.Compile()(row));

    Task<bool> IGenericCommandRepository<PaymentEntry, Guid>.ExistsAsync(Expression<Func<PaymentEntry, bool>> predicate, CancellationToken cancellationToken) =>
        Task.FromResult(Payments.Any(predicate.Compile()));
    void IGenericCommandRepository<PaymentEntry, Guid>.Delete(PaymentEntry entity) => throw new NotSupportedException();

    public Invoice? Invoice { get; set; }
    public List<PaymentEntry> Payments { get; } = [];
    public int AddCount { get; private set; }

    public IReadOnlyList<PaymentEntry> Reversals =>
        Payments.Where(x => x.Type == PaymentEntryType.Reversal).ToArray();

    public static MemoryInvoices With(Invoice invoice) => new() { Invoice = invoice };

    public Task<Invoice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Invoice is { } invoice && invoice.Id == id ? invoice : null);

    public Task<Invoice?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetByIdAsync(id, cancellationToken);

    public Task<Invoice?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Invoice is { } invoice && invoice.OrderId == orderId ? invoice : null);

    public void Add(Invoice invoice)
    {
        AddCount++;
        Invoice = invoice;
    }

    public void InsertLine(InvoiceLine line)
    {
    }

    public void Delete(Invoice invoice)
    {
    }

    public void SetOriginalRowVersion(Invoice invoice, byte[] rowVersion)
    {
    }

    Task<PaymentEntry?> IGenericCommandRepository<PaymentEntry, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Payments.SingleOrDefault(x => x.Id == id));

    public Task<PaymentEntry?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Payments.SingleOrDefault(x => x.IdempotencyKey == idempotencyKey));

    public Task<IReadOnlyList<PaymentEntry>> GetByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PaymentEntry>>(Payments.Where(x => x.InvoiceId == invoiceId).ToArray());

    public Task<long> GetReversedTotalAsync(Guid paymentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Payments
            .Where(x => x.Type == PaymentEntryType.Reversal && x.ParentPaymentId == paymentId)
            .Sum(x => x.AmountMinorUnits));

    public void Add(PaymentEntry entry) => Payments.Add(entry);

    public PaymentEntry AddPayment(long amount, string key, string method = "credit")
    {
        DateTime now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        FinanceFactory.Ok(Invoice!.RecordPayment(amount, today));
        PaymentEntry entry = FinanceFactory.Value(PaymentEntry.Record(
            Invoice.Id,
            null,
            PaymentEntryType.Payment,
            amount,
            method,
            key,
            key,
            now,
            string.Empty));
        Payments.Add(entry);
        return entry;
    }
}

internal sealed class MemoryCredits : ICreditAccountCommandRepository, ICreditReservationCommandRepository, ICreditLedgerCommandRepository
{
    Task<bool> IGenericCommandRepository<CreditAccount, Guid>.ExistsAsync(Expression<Func<CreditAccount, bool>> predicate, CancellationToken cancellationToken) =>
        Task.FromResult(Account is { } row && predicate.Compile()(row));
    void IGenericCommandRepository<CreditAccount, Guid>.Delete(CreditAccount entity) => throw new NotSupportedException();

    Task<bool> IGenericCommandRepository<CreditReservation, Guid>.ExistsAsync(Expression<Func<CreditReservation, bool>> predicate, CancellationToken cancellationToken) =>
        Task.FromResult(Reservation is { } row && predicate.Compile()(row));
    void IGenericCommandRepository<CreditReservation, Guid>.Delete(CreditReservation entity) => throw new NotSupportedException();

    Task<bool> IGenericCommandRepository<CreditLedger, Guid>.ExistsAsync(Expression<Func<CreditLedger, bool>> predicate, CancellationToken cancellationToken) =>
        Task.FromResult(Ledger is { } row && predicate.Compile()(row));
    void IGenericCommandRepository<CreditLedger, Guid>.Delete(CreditLedger entity) => throw new NotSupportedException();
    Task<CreditLedger?> IGenericCommandRepository<CreditLedger, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Ledger is { } row && row.Id == id ? row : null);

    public CreditAccount? Account { get; set; }
    public CreditReservation? Reservation { get; set; }
    public CreditLedger? Ledger { get; set; }

    public static MemoryCredits With(
        CreditAccount account,
        CreditReservation? reservation = null,
        CreditLedger? ledger = null) =>
        new()
        {
            Account = account,
            Reservation = reservation,
            Ledger = ledger
        };

    public Task<CreditAccount?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Account is { } account && account.Id == id ? account : null);

    public Task<CreditAccount?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Account is { } account && account.CustomerId == customerId ? account : null);

    public void Add(CreditAccount account) => Account = account;

    public void SetOriginalRowVersion(CreditAccount account, byte[] rowVersion)
    {
    }

    Task<CreditReservation?> IGenericCommandRepository<CreditReservation, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Reservation is { } reservation && reservation.Id == id ? reservation : null);

    public void Add(CreditReservation reservation) => Reservation = reservation;

    public Task<CreditLedger?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Ledger is { } ledger && ledger.IdempotencyKey == idempotencyKey ? ledger : null);

    public void Add(CreditLedger ledger) => Ledger = ledger;
}
