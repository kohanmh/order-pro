using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetApplications;

public sealed record GetApplicationsQuery() : IQuery<IReadOnlyList<ApplicationItemResponse>>;

public sealed record ApplicationItemResponse(int Id, string Name, string DisplayName);
