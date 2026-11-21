using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrand;

public sealed record GetAdminBrandQuery(Guid Id) : IQuery<BrandAdminDetailResponse>;
