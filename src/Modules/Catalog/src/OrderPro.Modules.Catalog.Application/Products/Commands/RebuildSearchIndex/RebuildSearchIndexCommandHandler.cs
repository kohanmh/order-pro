using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.RebuildSearchIndex;

internal sealed class RebuildSearchIndexCommandHandler(
    IProductCommandRepository productRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<RebuildSearchIndexCommand, SearchIndexMaintenanceResponse>
{
    public async Task<Result<SearchIndexMaintenanceResponse>> Handle(
        RebuildSearchIndexCommand request,
        CancellationToken cancellationToken)
    {
        int limit = Math.Clamp(request.Limit, 1, 5000);
        IReadOnlyList<Product> rows = await productRepository.GetForSearchRebuildAsync(limit, cancellationToken);
        int changed = rows.Count(x => x.SearchName != PersianSearchNormalizer.NormalizeCollapsed(x.Name));
        if (request.Apply && changed > 0)
        {
            DateTime now = dateTimeProvider.UtcNow;
            foreach (Product product in rows.Where(x => x.SearchName != PersianSearchNormalizer.NormalizeCollapsed(x.Name)))
            {
                product.RebuildSearchName(now);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new SearchIndexMaintenanceResponse(rows.Count, changed, request.Apply);
    }
}
