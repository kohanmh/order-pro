using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public static class InvoiceErrors
{
    public static Error NotFound(Guid invoiceId) =>
        Error.NotFound("Invoices.NotFound", $"The invoice with the identifier {invoiceId} was not found");

    public static readonly Error IdentifiersRequired =
        Error.Problem("Invoices.IdentifiersRequired", "Invoice identifiers are required");

    public static readonly Error InvalidLine =
        Error.Problem("Invoices.InvalidLine", "Invoice item values are invalid");

    public static readonly Error CannotReceivePayment =
        Error.Problem("Invoices.CannotReceivePayment", "Only an issued final invoice can receive payment");

    public static readonly Error InvalidPayment =
        Error.Problem("Invoices.InvalidPayment", "Payment exceeds invoice balance or is invalid");

    public static readonly Error InvalidReversal =
        Error.Problem("Invoices.InvalidReversal", "Reversal exceeds paid amount or is invalid");

    public static readonly Error CannotFinalize =
        Error.Problem("Invoices.CannotFinalize", "invoice_type_cannot_be_finalized");

    public static readonly Error InvalidStatus =
        Error.Problem("Invoices.InvalidStatus", "Invoice payment totals are invalid");

    public static readonly Error InvalidDocumentStatus =
        Error.Problem("Invoices.InvalidDocumentStatus", "Credit totals are invalid");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Invoices.InvalidIdempotencyKey", "Idempotency key is invalid");

    public static readonly Error InvalidPaymentEntry =
        Error.Problem("PaymentLedger.InvalidEntry", "Payment ledger values are invalid");
}

public static class InvoiceNumberPolicy
{
    public static Result<string> Generate(InvoiceDocumentType type, Guid invoiceId, DateTime issuedAt)
    {
        if (invoiceId == Guid.Empty)
        {
            return Result.Failure<string>(InvoiceErrors.IdentifiersRequired);
        }

        string prefix = Prefix(type);
        return $"{prefix}-{issuedAt:yyyyMMdd}-{invoiceId:N}".ToUpperInvariant();
    }

    private static string Prefix(InvoiceDocumentType type)
    {
        if (type == InvoiceDocumentType.Proforma)
        {
            return "PF";
        }

        if (type == InvoiceDocumentType.Return)
        {
            return "CN";
        }

        return "INV";
    }
}

public static class InvoiceIssuancePolicy
{
    public static bool CustomerMatchesOrder(Guid invoiceCustomerId, Guid orderCustomerId) =>
        invoiceCustomerId != Guid.Empty && invoiceCustomerId == orderCustomerId;

    public static bool PaymentMethodSelectable(bool isActive, bool editingHistoricalPayment) =>
        isActive || editingHistoricalPayment;

    public static bool TotalsMatch(long subtotal, long discount, long tax, long total, long lineNet) =>
        subtotal >= 0 && discount >= 0 && tax >= 0 && total == subtotal - discount + tax && total == lineNet;

    public static bool ReturnIsFinanciallyEligible(string status, IEnumerable<string> resolutions) =>
        status.Equals("received", StringComparison.OrdinalIgnoreCase)
        && resolutions.Any(x => x.Equals("credit", StringComparison.OrdinalIgnoreCase));

    public static long CreditLineNet(int quantity, long unitPrice, long discount, long tax) =>
        (long)quantity * unitPrice - discount + tax;

    public static bool CumulativeQuantityFits(int originalQuantity, int alreadyCreditedQuantity, int requestedQuantity) =>
        originalQuantity >= 0
        && alreadyCreditedQuantity >= 0
        && requestedQuantity > 0
        && alreadyCreditedQuantity + requestedQuantity <= originalQuantity;
}

public static class InvoicePaymentStatusPolicy
{
    public static Result<InvoiceStatus> Compute(long total, long netPaid, long reversed, DateOnly? dueDate, DateOnly today)
    {
        if (total < 0 || netPaid < 0 || netPaid > total || reversed < 0)
        {
            return Result.Failure<InvoiceStatus>(InvoiceErrors.InvalidStatus);
        }

        if (reversed > 0)
        {
            return netPaid == 0 ? InvoiceStatus.Refunded : InvoiceStatus.PartiallyRefunded;
        }

        if (netPaid >= total && total > 0)
        {
            return InvoiceStatus.Paid;
        }

        if (netPaid > 0)
        {
            return InvoiceStatus.PartiallyPaid;
        }

        return dueDate.HasValue && dueDate.Value < today ? InvoiceStatus.Overdue : InvoiceStatus.Unpaid;
    }

    public static string WireName(InvoiceStatus status) =>
        status switch
        {
            InvoiceStatus.PartiallyPaid => "partial",
            InvoiceStatus.PartiallyRefunded => "partially_refunded",
            _ => status.ToString().ToLowerInvariant()
        };
}

public static class InvoiceDocumentPolicy
{
    public static Result<InvoiceDocumentStatus> Recompute(long invoiceTotalMinorUnits, long activeCreditMinorUnits)
    {
        if (invoiceTotalMinorUnits < 0 || activeCreditMinorUnits < 0 || activeCreditMinorUnits > invoiceTotalMinorUnits)
        {
            return Result.Failure<InvoiceDocumentStatus>(InvoiceErrors.InvalidDocumentStatus);
        }

        if (activeCreditMinorUnits == 0)
        {
            return InvoiceDocumentStatus.Issued;
        }

        return activeCreditMinorUnits == invoiceTotalMinorUnits
            ? InvoiceDocumentStatus.Credited
            : InvoiceDocumentStatus.PartiallyCredited;
    }

    public static bool CanIssueCancellationCredit(long activeCreditMinorUnits) => activeCreditMinorUnits == 0;
}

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

    public static Result<Invoice> Create(Guid customerId, Guid orderId, DateTime issuedAt)
    {
        if (customerId == Guid.Empty || orderId == Guid.Empty)
        {
            return Result.Failure<Invoice>(InvoiceErrors.IdentifiersRequired);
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

public sealed class InvoiceLine : Entity
{
    private InvoiceLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid InvoiceId { get; private set; }
    public Guid? SourceOrderItemId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public long UnitPriceMinorUnits { get; private set; }
    public long UnitCostMinorUnits { get; private set; }
    public long DiscountMinorUnits { get; private set; }
    public decimal TaxPercent { get; private set; }
    public long TaxMinorUnits { get; private set; }
    public string PricingSource { get; private set; } = string.Empty;
    public string PricingReference { get; private set; } = string.Empty;
    public string ProductNameSnapshot { get; private set; } = string.Empty;
    public string ProductSkuSnapshot { get; private set; } = string.Empty;
    public string UnitSnapshot { get; private set; } = string.Empty;
    public string VendorNameSnapshot { get; private set; } = string.Empty;

    public Invoice Invoice { get; private set; } = null!;
    public long TotalMinorUnits => Quantity * UnitPriceMinorUnits;
    public long NetMinorUnits => TotalMinorUnits - DiscountMinorUnits + TaxMinorUnits;

    public static Result<InvoiceLine> Create(
        Guid invoiceId,
        Guid productId,
        Guid? sourceOrderItemId,
        string productNameSnapshot,
        string productSkuSnapshot,
        string unitSnapshot,
        string vendorNameSnapshot,
        int quantity,
        long unitPriceMinorUnits,
        long unitCostMinorUnits = 0,
        long discountMinorUnits = 0,
        decimal taxPercent = 0,
        long taxMinorUnits = 0,
        string pricingSource = "",
        string pricingReference = "")
    {
        long total = (long)quantity * unitPriceMinorUnits;
        if (quantity <= 0
            || unitPriceMinorUnits < 0
            || unitCostMinorUnits < 0
            || discountMinorUnits < 0
            || discountMinorUnits > total
            || taxPercent is < 0 or > 100
            || taxMinorUnits < 0)
        {
            return Result.Failure<InvoiceLine>(InvoiceErrors.InvalidLine);
        }

        return new InvoiceLine
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoiceId,
            ProductId = productId,
            SourceOrderItemId = sourceOrderItemId,
            ProductNameSnapshot = productNameSnapshot,
            ProductSkuSnapshot = productSkuSnapshot,
            UnitSnapshot = unitSnapshot,
            VendorNameSnapshot = vendorNameSnapshot,
            Quantity = quantity,
            UnitPriceMinorUnits = unitPriceMinorUnits,
            UnitCostMinorUnits = unitCostMinorUnits,
            DiscountMinorUnits = discountMinorUnits,
            TaxPercent = taxPercent,
            TaxMinorUnits = taxMinorUnits,
            PricingSource = pricingSource,
            PricingReference = pricingReference
        };
    }
}

public enum PaymentEntryType
{
    InvoiceIssued = 1,
    Payment = 2,
    Reversal = 3
}

public sealed class PaymentEntry : Entity
{
    private PaymentEntry()
    {
    }

    public Guid Id { get; private set; }
    public Guid InvoiceId { get; private set; }
    public Guid? ParentPaymentId { get; private set; }
    public PaymentEntryType Type { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public string Method { get; private set; } = string.Empty;
    public string Reference { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }
    public string RequestFingerprint { get; private set; } = string.Empty;

    public Invoice Invoice { get; private set; } = null!;

    public static Result<PaymentEntry> Record(
        Guid invoiceId,
        Guid? parentPaymentId,
        PaymentEntryType type,
        long amount,
        string method,
        string reference,
        string idempotencyKey,
        DateTime occurredAtUtc,
        string fingerprint)
    {
        bool amountValid = type == PaymentEntryType.InvoiceIssued ? amount >= 0 : amount > 0;
        if (invoiceId == Guid.Empty || !amountValid)
        {
            return Result.Failure<PaymentEntry>(InvoiceErrors.InvalidPaymentEntry);
        }

        Result<string> key = FinanceText.Required(idempotencyKey, 160, InvoiceErrors.InvalidIdempotencyKey);
        if (key.IsFailure)
        {
            return Result.Failure<PaymentEntry>(key.Error);
        }

        return new PaymentEntry
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoiceId,
            ParentPaymentId = parentPaymentId,
            Type = type,
            AmountMinorUnits = amount,
            Method = (method ?? string.Empty).Trim(),
            Reference = (reference ?? string.Empty).Trim(),
            IdempotencyKey = key.Value,
            OccurredAtUtc = occurredAtUtc,
            RequestFingerprint = (fingerprint ?? string.Empty).Trim()
        };
    }
}
