using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

namespace OrderPro.Modules.Assistant.Domain;

public interface ICheckoutPreviewCommandRepository : IGenericCommandRepository<CheckoutPreview, Guid>
{
    Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken);
}
