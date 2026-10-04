using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;

public sealed record GetAdminHomepageSectionQuery(Guid Id) : IQuery<HomepageSectionAdminDetailResponse>;
