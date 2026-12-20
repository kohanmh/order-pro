using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;

namespace OrderPro.Modules.Customers.Infrastructure.Integrations.Ordering;

internal sealed class OrderingMethodsClient(HttpClient httpClient) : IOrderingMethodsClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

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
        catch (HttpRequestException)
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

        HttpResponseMessage response = await httpClient.GetAsync(
            $"v1/ordering/admin/methods/{kind}",
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        List<MethodRow>? methods =
            await response.Content.ReadFromJsonAsync<List<MethodRow>>(JsonOptions, cancellationToken);

        if (methods is null)
        {
            return false;
        }

        var active = methods
            .Where(x => x.IsActive)
            .Select(x => x.Id)
            .ToHashSet();

        return distinct.All(active.Contains);
    }

    private sealed record MethodRow(Guid Id, bool IsActive);
}
