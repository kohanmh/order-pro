using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class RecomputeAdminRfm : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/rfm/recompute", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(new RecomputeRfmCommand(), cancellationToken);
            return result.Match(count => Results.Ok(new { computed = count }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
