using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Methods;

internal sealed class PaymentMethodCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<PaymentMethod, Guid, OrderingDbContext>(context), IPaymentMethodCommandRepository
{
    public override Task<PaymentMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<PaymentMethod>(x => x.Id == id, cancellationToken);

    public Task<PaymentMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<PaymentMethod>(x => x.Code == code, cancellationToken);

    public async Task<IReadOnlyList<PaymentMethod>> ListAsync(CancellationToken cancellationToken = default) =>
        await LoadRelatedOrderedAsync<PaymentMethod, bool>(c => c.IsActive, x => x.IsDefault, true, true, cancellationToken);

}
