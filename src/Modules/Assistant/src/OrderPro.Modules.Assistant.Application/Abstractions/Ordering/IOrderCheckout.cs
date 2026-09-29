using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Ordering;

public interface IOrderCheckout
{
    Task<Result<string>> PreviewAsync(Guid cartId, string bearer, string bodyJson, CancellationToken cancellationToken);
    Task<Result<string>> ConfirmAsync(Guid cartId, string bearer, string bodyJson, CancellationToken cancellationToken);
}
