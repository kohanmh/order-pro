using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderStats;

namespace OrderPro.Modules.Ordering.Presentation.Admin;

internal sealed class GetIntelOrderStats : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/intel-order-stats", async (
            int? days,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<IntelOrderStatResponse>> result =
                await sender.Send(new GetIntelOrderStatsQuery(days ?? 365), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<IntelOrderStatResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Admin);
    }
}
