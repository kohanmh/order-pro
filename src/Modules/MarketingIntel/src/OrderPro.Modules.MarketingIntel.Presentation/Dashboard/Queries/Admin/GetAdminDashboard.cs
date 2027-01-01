using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries.IntelDashboards;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class GetAdminDashboard : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/dashboard", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IntelDashboard> result = await sender.Send(new GetIntelDashboardQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
