using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;

namespace OrderPro.Modules.Customers.Infrastructure.Integrations.Ordering;

internal sealed class OrderingMethodsClient(IOrderingMethodsApi ordering) : IOrderingMethodsClient
{
    public async Task<OrderingMethodValidationResult> ValidateAsync(
        IReadOnlyCollection<Guid> paymentMethodIds,
        IReadOnlyCollection<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default)
    {
        try
        {
            bool paymentsOk = await ValidateKindAsync("payment", paymentMethodIds, cancellationToken);
            bool deliveriesOk = await ValidateKindAsync("delivery", deliveryMethodIds, cancellationToken);
            return new OrderingMethodValidationResult(true, paymentsOk, deliveriesOk);
        }
        catch (Exception exception) when (exception is System.Data.Common.DbException or TimeoutException)
        {
            return new OrderingMethodValidationResult(false, false, false);
        }
        catch (TaskCanceledException)
        {
            return new OrderingMethodValidationResult(false, false, false);
        }
    }

    private async Task<bool> ValidateKindAsync(
        string kind,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = [.. ids.Where(x => x != Guid.Empty).Distinct()];
        if (distinct.Length == 0)
        {
            return true;
        }

        Result<IReadOnlyList<Guid>> result = await ordering.GetActiveMethodIdsAsync(kind, cancellationToken);
        return result.IsSuccess && distinct.All(result.Value.ToHashSet().Contains);
    }
}
