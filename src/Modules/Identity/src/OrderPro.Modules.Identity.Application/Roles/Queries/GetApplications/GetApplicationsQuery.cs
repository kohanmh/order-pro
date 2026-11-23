namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetApplications;

public sealed record GetApplicationsQuery() : IQuery<IReadOnlyList<ApplicationItemResponse>>;
