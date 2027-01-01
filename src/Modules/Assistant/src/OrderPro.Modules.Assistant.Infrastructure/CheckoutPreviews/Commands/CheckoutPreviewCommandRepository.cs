using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.CheckoutPreviews.Commands;

internal sealed class CheckoutPreviewCommandRepository(CommandRepositoryContext<AssistantDbContext> context)
    : GenericCommandRepository<CheckoutPreview, Guid, AssistantDbContext>(context), ICheckoutPreviewCommandRepository
{
    public Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken) =>
        FirstRelatedAsync<CheckoutPreview>(item => item.Token == token, cancellationToken);
}
