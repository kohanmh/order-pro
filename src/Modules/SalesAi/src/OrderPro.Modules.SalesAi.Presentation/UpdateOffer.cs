using System.Text.Json;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.UpdateOffer;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class UpdateOffer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("sales-ai/offers/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(ToCommand(id, request), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid? ProductId { get; init; }
        public Guid? PolicyId { get; init; }
        public Guid? StoreId { get; init; }
        public Guid? OpportunityId { get; init; }
        public Guid? UserId { get; init; }
        public decimal OfferPriceMinorUnits { get; init; }
        public decimal? ListPriceMinorUnits { get; init; }
        public decimal? DiscountPercent { get; init; }
        public int SuggestedQuantity { get; init; }
        public string? OfferKind { get; init; }
        public string? Status { get; init; }
        public string? ApprovalStatus { get; init; }
        public string? Pitch { get; init; }
        public string? Reason { get; init; }
        public JsonElement TermsJson { get; init; }
        public JsonElement Snapshot { get; init; }
        public DateTime? ExpiresAtUtc { get; init; }
        public string? IdempotencyKey { get; init; }
    }

    internal static UpdateOfferCommand ToCommand(Guid id, Request request)
    {
        string? terms = ToJsonText(request.TermsJson) ?? ToJsonText(request.Snapshot);
        return new UpdateOfferCommand(
            id,
            request.CustomerId,
            EmptyToNull(request.ProductId),
            request.OfferPriceMinorUnits,
            EmptyToNull(request.PolicyId),
            EmptyToNull(request.StoreId),
            EmptyToNull(request.OpportunityId),
            EmptyToNull(request.UserId),
            request.ListPriceMinorUnits,
            request.DiscountPercent,
            request.SuggestedQuantity <= 0 ? 1 : request.SuggestedQuantity,
            request.OfferKind,
            string.IsNullOrWhiteSpace(request.Status) ? "Proposed" : request.Status,
            request.ApprovalStatus,
            request.Pitch,
            request.Reason,
            terms,
            request.ExpiresAtUtc);
    }

    private static Guid? EmptyToNull(Guid? id) =>
        id is Guid value && value != Guid.Empty ? value : null;

    private static string? ToJsonText(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            _ => value.GetRawText()
        };
    }
}
