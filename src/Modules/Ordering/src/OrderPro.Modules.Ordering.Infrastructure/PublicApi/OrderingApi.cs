using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Methods;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Infrastructure.PublicApi;

internal sealed class OrderingApi(ISender sender, ILogger<OrderingApi> logger) : IOrderingApi
{
    public Task<IReadOnlyDictionary<Guid, string>> GetPaymentMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("payment", ids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetDeliveryMethodNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        GetNamesAsync("delivery", ids, cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        string kind,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = [.. ids.Where(id => id != Guid.Empty).Distinct()];
        if (distinct.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyList<OrderMethodResponse>> result = await sender.Send(
            new GetOrderMethodsQuery(kind, ActiveOnly: false),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "OrderingApi Get{Kind}MethodNamesAsync failed: {ErrorCode} - {ErrorMessage}",
                    kind,
                    result.Error.Code,
                    result.Error.Description);
            }

            return new Dictionary<Guid, string>();
        }

        HashSet<Guid> wanted = [.. distinct];
        return result.Value
            .Where(item => wanted.Contains(item.Id))
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
    }
}
