using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

public interface IProofObjectStore
{
    Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken);

    Task<Result<Stream>> OpenReadAsync(string objectKey, CancellationToken cancellationToken);

    Task<Result> WriteAsync(string objectKey, Stream content, CancellationToken cancellationToken);
}
