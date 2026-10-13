using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Queries.GetReturnReceipts;

namespace OrderPro.Modules.Ordering.Presentation.Returns;

internal sealed class GetReturnReceipts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/returns/receipts", async (
            Guid? returnRequestId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ReturnReceiptResponse>> result =
                await sender.Send(new GetReturnReceiptsQuery(returnRequestId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<ReturnReceiptResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Returns);
    }
}
