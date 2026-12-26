namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetApplications;

public sealed record GetApplicationsQuery(string SearchTerm = "") : IQuery<IReadOnlyList<ApplicationItemResponse>>;
