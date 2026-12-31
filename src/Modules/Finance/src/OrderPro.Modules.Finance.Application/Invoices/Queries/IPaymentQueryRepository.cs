namespace OrderPro.Modules.Finance.Application.Invoices.Queries;

internal interface IPaymentQueryRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<PaymentResponse?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentResponse>> ListAsync(Guid? invoiceId, string? type, string? search, Guid after, int take, CancellationToken cancellationToken);
}
