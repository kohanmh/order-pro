using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderCounts;

namespace OrderPro.Modules.Ordering.Presentation.Admin;

internal sealed class GetIntelOrderCounts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/intel-order-counts", async (
            IntelOrderCountsBody body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<IntelOrderCountResponse>> result = await sender.Send(
                new GetIntelOrderCountsQuery(body.CustomerIds ?? [], body.Days),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<IntelOrderCountResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Admin);
    }

    internal sealed class IntelOrderCountsBody
    {
        public Guid[]? CustomerIds { get; init; }
        public int Days { get; init; } = 90;
    }
}
