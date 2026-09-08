using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Provinces.Queries.GetProvinces;

public sealed record GetProvincesQuery() : IQuery<IReadOnlyList<ProvinceResponse>>;