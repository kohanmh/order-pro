
using OrderPro.Modules.Finance.Domain;
using OrderPro.Modules.Finance.Domain.Invoices.Events;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
namespace OrderPro.Modules.Finance.Domain.Invoices;

public sealed class Invoice : AggregateRoot
{
    private readonly List<InvoiceLine> _lines = [];

    private Invoice()
    {
    }

    private Invoice(
        Guid id,
        Guid customerId,
        Guid orderId,
        string invoiceNumber,
        string currency,
        DateTime issuedAtUtc,
        DateOnly? dueDate,
        InvoiceHeaderSnapshots snapshots)
        : base(id)
    {
        CustomerId = customerId;
        OrderId = orderId;
        InvoiceNumber = invoiceNumber;
        Currency = currency;
        DocumentType = InvoiceDocumentType.Final;
        DocumentStatus = InvoiceDocumentStatus.Issued;
        IssuedAtUtc = issuedAtUtc;
        DueDate = dueDate;
        Status = InvoiceStatus.Unpaid;
        CustomerNameSnapshot = snapshots.CustomerName;
        StoreNameSnapshot = snapshots.StoreName;
        VendorNameSnapshot = snapshots.VendorName;
        CustomerNationalCodeSnapshot = snapshots.CustomerNationalCode;
        CustomerEconomicCodeSnapshot = snapshots.CustomerEconomicCode;
        CustomerAddressSnapshot = snapshots.CustomerAddress;
        CustomerPostalCodeSnapshot = snapshots.CustomerPostalCode;
        StoreAddressSnapshot = snapshots.StoreAddress;
    }

    public Guid CustomerId { get; private set; }
    public Guid OrderId { get; private set; }
    public string InvoiceNumber { get; private set; } = string.Empty;
    public InvoiceDocumentType DocumentType { get; private set; } = InvoiceDocumentType.Final;
    public string CustomerNameSnapshot { get; private set; } = string.Empty;
    public string StoreNameSnapshot { get; private set; } = string.Empty;
    public string VendorNameSnapshot { get; private set; } = string.Empty;
    public string CustomerNationalCodeSnapshot { get; private set; } = string.Empty;
    public string CustomerEconomicCodeSnapshot { get; private set; } = string.Empty;
    public string CustomerAddressSnapshot { get; private set; } = string.Empty;
    public string CustomerPostalCodeSnapshot { get; private set; } = string.Empty;
    public string StoreAddressSnapshot { get; private set; } = string.Empty;
    public string Currency { get; private set; } = string.Empty;
    public long TotalMinorUnits { get; private set; }
    public long PaidMinorUnits { get; private set; }
    public long CreditedMinorUnits { get; private set; }
    public long ReversedMinorUnits { get; private set; }
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Unpaid;
    public InvoiceDocumentStatus DocumentStatus { get; private set; } = InvoiceDocumentStatus.Issued;
    public DateTime IssuedAtUtc { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public Guid? VoidedBy { get; private set; }
    public DateTime? VoidedAtUtc { get; private set; }
    public string VoidReason { get; private set; } = string.Empty;
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<InvoiceLine> Lines => _lines.AsReadOnly();
    public long OutstandingMinorUnits => TotalMinorUnits - PaidMinorUnits;
    public bool CanReceivePayment =>
        DocumentType == InvoiceDocumentType.Final && DocumentStatus == InvoiceDocumentStatus.Issued;

    public static Result<Invoice> Create(
        Guid customerId,
        Guid orderId,
        string currency,
        DateTime issuedAt,
        InvoiceHeaderSnapshots? header = null,
        DateOnly? dueDate = null)
    {
        if (customerId == Guid.Empty || orderId == Guid.Empty)
        {
            return Result.Failure<Invoice>(InvoiceErrors.IdentifiersRequired);
        }

        string currencyCode = (currency ?? string.Empty).Trim().ToUpperInvariant();
        if (currencyCode.Length != 3)
        {
            return Result.Failure<Invoice>(InvoiceErrors.InvalidCurrency);
        }

        var id = Guid.NewGuid();
        Result<string> number = InvoiceNumberPolicy.Generate(InvoiceDocumentType.Final, id, issuedAt);
        if (number.IsFailure)
        {
            return Result.Failure<Invoice>(number.Error);
        }

        InvoiceHeaderSnapshots snapshots = header ?? InvoiceHeaderSnapshots.Empty;
        return new Invoice(
            id,
            customerId,
            orderId,
            number.Value,
            currencyCode,
            issuedAt,
            dueDate,
            snapshots);
    }

    public Result AddLine(InvoiceLine line)
    {
        _lines.Add(line);
        TotalMinorUnits = _lines.Sum(x => x.NetMinorUnits);
        return Result.Success();
    }

    public Result RecordPayment(long amount, DateOnly today)
    {
        if (!CanReceivePayment)
        {
            return Result.Failure(InvoiceErrors.CannotReceivePayment);
        }

        if (amount <= 0 || PaidMinorUnits + amount > TotalMinorUnits)
        {
            return Result.Failure(InvoiceErrors.InvalidPayment);
        }

        PaidMinorUnits += amount;
        return RefreshStatus(today);
    }

    public Result ReversePayment(long amount, DateOnly today)
    {
        if (amount <= 0 || amount > PaidMinorUnits)
        {
            return Result.Failure(InvoiceErrors.InvalidReversal);
        }

        PaidMinorUnits -= amount;
        ReversedMinorUnits += amount;
        return RefreshStatus(today);
    }

    public Result FinalizeForDeliveredOrder()
    {
        if (DocumentType == InvoiceDocumentType.Final)
        {
            return Result.Success();
        }

        if (DocumentType != InvoiceDocumentType.Proforma)
        {
            return Result.Failure(InvoiceErrors.CannotFinalize);
        }

        Result<string> number = InvoiceNumberPolicy.Generate(InvoiceDocumentType.Final, Id, IssuedAtUtc);
        if (number.IsFailure)
        {
            return number;
        }

        DocumentType = InvoiceDocumentType.Final;
        InvoiceNumber = number.Value;
        return Result.Success();
    }

    public void RecordIssued() => Raise(new InvoiceIssuedDomainEvent(Id, OrderId));

    public Result ApplyCredit(long amount)
    {
        if (DocumentStatus == InvoiceDocumentStatus.Void)
        {
            return Result.Failure(InvoiceErrors.AlreadyVoid);
        }

        Result<InvoiceDocumentStatus> status = InvoiceDocumentPolicy.Recompute(TotalMinorUnits, CreditedMinorUnits + amount);
        if (status.IsFailure)
        {
            return status;
        }

        CreditedMinorUnits += amount;
        DocumentStatus = status.Value;
        return Result.Success();
    }

    public Result ReverseCredit(long amount)
    {
        if (amount <= 0 || amount > CreditedMinorUnits)
        {
            return Result.Failure(InvoiceErrors.InvalidDocumentStatus);
        }

        Result<InvoiceDocumentStatus> status = InvoiceDocumentPolicy.Recompute(TotalMinorUnits, CreditedMinorUnits - amount);
        if (status.IsFailure)
        {
            return status;
        }

        CreditedMinorUnits -= amount;
        DocumentStatus = status.Value;
        return Result.Success();
    }

    public void ApplyHeaderSnapshots(
        string customerName,
        string storeName,
        string vendorName,
        string customerNationalCode,
        string customerEconomicCode,
        string customerAddress,
        string customerPostalCode,
        string storeAddress)
    {
        var snapshots = InvoiceHeaderSnapshots.Create(
            customerName,
            storeName,
            vendorName,
            customerNationalCode,
            customerEconomicCode,
            customerAddress,
            customerPostalCode,
            storeAddress);
        CustomerNameSnapshot = snapshots.CustomerName;
        StoreNameSnapshot = snapshots.StoreName;
        VendorNameSnapshot = snapshots.VendorName;
        CustomerNationalCodeSnapshot = snapshots.CustomerNationalCode;
        CustomerEconomicCodeSnapshot = snapshots.CustomerEconomicCode;
        CustomerAddressSnapshot = snapshots.CustomerAddress;
        CustomerPostalCodeSnapshot = snapshots.CustomerPostalCode;
        StoreAddressSnapshot = snapshots.StoreAddress;
    }

    public void SetDueDate(DateOnly? dueDate) => DueDate = dueDate;

    public Result Void(Guid actor, string reason, DateTime now) => VoidDocument(actor, reason, now);

    public Result VoidDocument(Guid actor, string reason, DateTime now)
    {
        if (DocumentStatus == InvoiceDocumentStatus.Void)
        {
            return Result.Success();
        }

        if (actor == Guid.Empty)
        {
            return Result.Failure(InvoiceErrors.VoidReasonRequired);
        }

        Result<string> voidReason = FinanceText.Required(reason, 2000, InvoiceErrors.VoidReasonRequired);
        if (voidReason.IsFailure)
        {
            return voidReason;
        }

        if (DocumentType == InvoiceDocumentType.Final && (PaidMinorUnits > 0 || CreditedMinorUnits > 0))
        {
            return Result.Failure(InvoiceErrors.CannotVoidSettled);
        }

        DocumentStatus = InvoiceDocumentStatus.Void;
        VoidedBy = actor;
        VoidedAtUtc = now;
        VoidReason = voidReason.Value;
        return Result.Success();
    }

    public Result RefreshStatus(DateOnly today)
    {
        Result<InvoiceStatus> status = InvoicePaymentStatusPolicy.Compute(
            TotalMinorUnits,
            PaidMinorUnits,
            ReversedMinorUnits,
            DueDate,
            today);
        if (status.IsFailure)
        {
            return status;
        }

        Status = status.Value;
        return Result.Success();
    }
}

public sealed record InvoiceHeaderSnapshots(
    string CustomerName,
    string StoreName,
    string VendorName,
    string CustomerNationalCode,
    string CustomerEconomicCode,
    string CustomerAddress,
    string CustomerPostalCode,
    string StoreAddress)
{
    public static InvoiceHeaderSnapshots Empty { get; } = new(
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty);

    public static InvoiceHeaderSnapshots Create(
        string? customerName,
        string? storeName,
        string? vendorName,
        string? customerNationalCode,
        string? customerEconomicCode,
        string? customerAddress,
        string? customerPostalCode,
        string? storeAddress) =>
        new(
            (customerName ?? string.Empty).Trim(),
            (storeName ?? string.Empty).Trim(),
            (vendorName ?? string.Empty).Trim(),
            (customerNationalCode ?? string.Empty).Trim(),
            (customerEconomicCode ?? string.Empty).Trim(),
            (customerAddress ?? string.Empty).Trim(),
            (customerPostalCode ?? string.Empty).Trim(),
            (storeAddress ?? string.Empty).Trim());
}
