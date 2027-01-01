using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ApproveOffer;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ExpireOffer;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.RejectOffer;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;
using OrderPro.Modules.SalesAi.Domain;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class ExecuteAdminOfferAction : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/sales-ai/offers/{id:guid}/action", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string action = (request.Action ?? string.Empty).Trim().ToLowerInvariant();
            Result result = action switch
            {
                "apply" => await sender.Send(new ApplyOfferToCartCommand(id, request.StoreId, request.IdempotencyKey), cancellationToken),
                "approve" => await sender.Send(new ApproveOfferCommand(id), cancellationToken),
                "reject" => await sender.Send(new RejectOfferCommand(id), cancellationToken),
                "expire" => await sender.Send(new ExpireOfferCommand(id), cancellationToken),
                _ => Result.Failure(SalesAiErrors.InvalidTransition)
            };
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public string? Action { get; init; }
        public Guid? StoreId { get; init; }
        public string? IdempotencyKey { get; init; }
    }
}
