namespace OrderPro.Modules.Finance.Domain.Invoices;

public enum InvoiceStatus { Unpaid = 1, PartiallyPaid = 2, Paid = 3, PartiallyRefunded = 4, Refunded = 5, Overdue = 6 }
