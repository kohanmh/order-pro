using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

public sealed record VisitorNamedRef(Guid Id, string Name);

public sealed record VisitorProfileListItemResponse(
    Guid Id,
    VisitorNamedRef User,
    string Code,
    VisitorNamedRef? Supervisor,
    VisitorNamedRef? SalesLine,
    Guid? VendorBranchId,
    decimal? OutSourceId,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion);

public sealed record GetVisitorProfilesQuery(string AccessToken = "")
    : IQuery<IReadOnlyList<VisitorProfileListItemResponse>>;
