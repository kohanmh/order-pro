using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Settlements;
using OrderPro.Modules.Ordering.Application.Settlements.Queries.GetRouteSettlementPlan;

namespace OrderPro.Modules.Ordering.Presentation.Settlements;

internal sealed class GetRouteSettlementPlan : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/routing/routes/{id:guid}/settlement", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<RouteSettlementPlanLineResponse>> result =
                await sender.Send(new GetRouteSettlementPlanQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageSettlements)
        .Produces<Result<IReadOnlyList<RouteSettlementPlanLineResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Settlements);
    }
}
