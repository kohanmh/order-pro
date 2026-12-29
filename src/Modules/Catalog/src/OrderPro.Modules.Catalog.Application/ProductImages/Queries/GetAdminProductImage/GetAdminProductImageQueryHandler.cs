using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImage;

internal sealed class GetAdminProductImageQueryHandler(
    IProductImageQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetAdminProductImageQuery, ProductImageAdminResponse>
{
    public async Task<Result<ProductImageAdminResponse>> Handle(
        GetAdminProductImageQuery request,
        CancellationToken cancellationToken)
    {

        ProductImageAdminRow? row = await repository.GetAdminProductImageAsync(request.Id, cancellationToken);

        if (row is null)
        {
            return Result.Failure<ProductImageAdminResponse>(ProductImageErrors.NotFound(request.Id));
        }

        return ProductImageAdminMapping.Map(row, storage);
    }
}
