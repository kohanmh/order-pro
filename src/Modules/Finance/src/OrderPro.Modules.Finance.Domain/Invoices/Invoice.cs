using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Domain.Invoices.Events;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public sealed class Invoice : Entity
{
    private readonly List<InvoiceLine> _lines = [];

    private Invoice()
    {
    }

    public Guid Id { get; private set; }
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
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<InvoiceLine> Lines => _lines.AsReadOnly();
    public long OutstandingMinorUnits => TotalMinorUnits - PaidMinorUnits;
    public bool CanReceivePayment =>
        DocumentType == InvoiceDocumentType.Final && DocumentStatus == InvoiceDocumentStatus.Issued;

    public static Result<Invoice> Create(Guid customerId, Guid orderId, string currency, DateTime issuedAt)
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

        return new Invoice
        {
            Id = id,
            CustomerId = customerId,
            OrderId = orderId,
            InvoiceNumber = number.Value,
            Currency = currencyCode,
            DocumentType = InvoiceDocumentType.Final,
            DocumentStatus = InvoiceDocumentStatus.Issued,
            IssuedAtUtc = issuedAt,
            Status = InvoiceStatus.Unpaid
        };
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
        Result<InvoiceDocumentStatus> status = InvoiceDocumentPolicy.Recompute(TotalMinorUnits, CreditedMinorUnits + amount);
        if (status.IsFailure)
        {
            return status;
        }

        CreditedMinorUnits += amount;
        DocumentStatus = status.Value;
        return Result.Success();
    }

    private Result RefreshStatus(DateOnly today)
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
