using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Roi.Queries.GetSalesRoi;
using OrderPro.Modules.SalesAi.Domain;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class GetRoi : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("sales-ai/roi", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<SalesRoi> result = await sender.Send(new GetSalesRoiQuery(), cancellationToken);
            return result.Match(roi => Results.Ok(new { acceptedOffers = roi.AcceptedOffers, acceptedAmount = roi.AcceptedAmount }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
