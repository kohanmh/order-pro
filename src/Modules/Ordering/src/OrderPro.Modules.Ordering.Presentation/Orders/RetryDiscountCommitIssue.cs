using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Ordering.Application.Orders.Commands.RetryDiscountCommitIssue;

namespace OrderPro.Modules.Ordering.Presentation.Orders;

internal sealed class RetryDiscountCommitIssue : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/discount-commit-issues/{messageId:guid}/retry", async (
            Guid messageId,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new RetryDiscountCommitIssueCommand(
                messageId, request.OrderId, request.ReservationId), cancellationToken);
            return result.Match(() => Results.Accepted(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageOrdering)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }

    internal sealed class Request
    {
        public Guid OrderId { get; init; }
        public Guid ReservationId { get; init; }
    }
}
