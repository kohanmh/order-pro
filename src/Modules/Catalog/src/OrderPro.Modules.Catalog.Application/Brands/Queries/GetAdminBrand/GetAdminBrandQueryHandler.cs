using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrand;

internal sealed class GetAdminBrandQueryHandler(
    IBrandQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetAdminBrandQuery, BrandAdminDetailResponse>
{
    public async Task<Result<BrandAdminDetailResponse>> Handle(
        GetAdminBrandQuery request,
        CancellationToken cancellationToken)
    {

        BrandDetailRow? row = await repository.GetAdminBrandAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<BrandAdminDetailResponse>(BrandErrors.NotFound(request.Id));
        }

        return new BrandAdminDetailResponse(
            row.Id,
            row.Name,
            row.Slug,
            row.LatinName,
            storage.ToPublicPath(row.ImagePath),
            row.Priority,
            row.IsActive,
            row.IsFavourite,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion));
    }

    internal sealed record BrandDetailRow(
        Guid Id,
        string Name,
        string Slug,
        string LatinName,
        string ImagePath,
        int Priority,
        bool IsActive,
        bool IsFavourite,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}
