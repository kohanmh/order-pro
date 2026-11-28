using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;

public sealed record GetHomepageQuery(
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    Guid? VisitorVendorBranchId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null) : IQuery<IReadOnlyList<HomepageSectionResponse>>;
