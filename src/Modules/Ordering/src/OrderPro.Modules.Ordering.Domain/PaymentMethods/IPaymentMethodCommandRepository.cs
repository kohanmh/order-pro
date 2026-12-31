namespace OrderPro.Modules.Ordering.Domain.PaymentMethods;

public interface IPaymentMethodCommandRepository : IGenericCommandRepository<PaymentMethod, Guid>
{
    Task<PaymentMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentMethod>> ListAsync(CancellationToken cancellationToken = default);

}
