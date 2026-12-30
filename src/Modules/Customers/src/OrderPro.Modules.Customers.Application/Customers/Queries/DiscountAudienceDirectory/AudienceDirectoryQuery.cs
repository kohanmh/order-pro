using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.DiscountAudienceDirectory;

public sealed record AudienceDirectoryQuery(string Scopes, string? ExactCode, string Search, int Offset, int Limit, bool DirectVendorCount = false)
    : IQuery<IReadOnlyList<AudienceDirectoryRow>>;

public sealed record AudienceDirectoryRow(Guid Id, int Total, string Code, string Name);
