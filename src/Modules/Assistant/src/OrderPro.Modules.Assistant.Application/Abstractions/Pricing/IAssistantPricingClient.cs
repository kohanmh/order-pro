using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Pricing;

public interface IAssistantPricingClient
{
    Task<IReadOnlyList<AssistantProductHit>> ApplyOffersAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<AssistantProductHit> products,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantResolvedOffer>> ResolveOffersAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<(Guid ProductId, int Quantity)> lines,
        CancellationToken cancellationToken);
}
