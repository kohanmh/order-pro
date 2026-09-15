using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;

public sealed record GetAdminHomepageSectionQuery(Guid Id) : IQuery<HomepageSectionAdminResponse>;
