using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrand;
using OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrands;
using OrderPro.Modules.Catalog.Application.Brands.Queries.GetBrands;
using OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries;

internal interface IBrandQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<GetBrandsQueryHandler.BrandRow> Items)> GetBrandsAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken);

    Task<(int TotalCount, List<GetAdminBrandsQueryHandler.BrandListRow> Items)> GetAdminBrandsAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken);

    Task<GetAdminBrandQueryHandler.BrandDetailRow?> GetAdminBrandAsync(Guid id, CancellationToken cancellationToken);

    Task<List<SearchBrandsQueryHandler.BrandRow>> SearchBrandsAsync(string? search, string normalized, DateTime? createdAt, Guid? id, int take, CancellationToken cancellationToken);
}
