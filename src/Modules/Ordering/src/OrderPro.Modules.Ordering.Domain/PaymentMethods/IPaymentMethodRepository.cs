

namespace OrderPro.Modules.Ordering.Domain.PaymentMethods;

public interface IPaymentMethodRepository
{
    Task<PaymentMethod?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PaymentMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentMethod>> ListAsync(CancellationToken cancellationToken = default);

    void Insert(PaymentMethod method);
}
