using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayment;

internal sealed class GetPaymentQueryHandler(IPaymentQueryRepository payments)
    : IQueryHandler<GetPaymentQuery, PaymentResponse>
{
    public async Task<Result<PaymentResponse>> Handle(
        GetPaymentQuery request,
        CancellationToken cancellationToken)
    {
        PaymentResponse? row = await payments.FindAsync(request.Id, cancellationToken);

        if (row is null)
        {
            Result.Failure<PaymentResponse>(InvoiceErrors.PaymentNotFound);
        }

        return row;
    }
}
