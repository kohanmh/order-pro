using System.Text.Json;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ProposeOffer;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateAdminOffer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/sales-ai/offers", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string? terms = ToJsonText(request.TermsJson) ?? ToJsonText(request.Snapshot);

            Result<Guid> result = await sender.Send(
                new ProposeOfferCommand(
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
                    request.ExpiresAtUtc),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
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
