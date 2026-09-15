using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrands;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrand;

public sealed record GetAdminBrandQuery(Guid Id) : IQuery<BrandAdminResponse>;
