namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayment;

public sealed record GetPaymentQuery(Guid Id) : IQuery<PaymentResponse>;
