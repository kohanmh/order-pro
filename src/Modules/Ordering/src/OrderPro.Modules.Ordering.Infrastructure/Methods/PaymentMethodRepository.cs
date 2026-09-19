using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Methods;

internal sealed class PaymentMethodRepository(OrderingDbContext context) : IPaymentMethodRepository
{
    public Task<PaymentMethod?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.PaymentMethods.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<PaymentMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        context.PaymentMethods.FirstOrDefaultAsync(x => x.Code == code, cancellationToken);

    public async Task<IReadOnlyList<PaymentMethod>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.PaymentMethods
            .OrderByDescending(x => x.IsDefault)
            .ThenBy(x => x.SortOrder)
            .ToListAsync(cancellationToken);

    public void Insert(PaymentMethod method) => context.PaymentMethods.Add(method);
}
