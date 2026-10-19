using System.Security.Claims;
using System.Text.Json;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Commands;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;
using OrderPro.Modules.SalesAi.Domain;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class SalesAiAdminEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        RouteGroupBuilder admin = app.MapGroup("intelligence/admin/sales-ai")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.SalesAi);

        admin.MapGet("policies", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListPoliciesQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.Read);

        admin.MapPost("policies", async (PolicyAdminBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            string json = JsonSerializer.Serialize(new
            {
                code = body.Code,
                priority = body.Priority,
                maxDiscountPercent = body.MaxDiscountPercent,
                maxOffersPerDay = body.MaxOffersPerDay
            });
            Result<Guid> result = await sender.Send(new CreateSalesPolicyCommand(body.Name, json), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.Write);

        admin.MapGet("roi", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new GetSalesRoiQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.Read);

        admin.MapGet("decisions", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListDecisionsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.Read);

        admin.MapGet("opportunities", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListOpportunitiesQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.Read);

        admin.MapGet("offers", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListOffersQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.Read);

        admin.MapGet("offer-events", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListOfferEventsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.Read);

        admin.MapGet("briefings", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListBriefingsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.Read);

        admin.MapPost("opportunities", async (OpportunityAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new OpenSalesOpportunityCommand(body.CustomerId, body.ProductId, body.Title, body.Score), cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write);

        admin.MapPost("offers", async (OfferAdminBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Guid productId = body.ProductId ?? Guid.Empty;
            Result<Guid> result = await sender.Send(
                new ProposeOfferCommand(
                    body.CustomerId,
                    productId,
                    body.OfferPriceMinorUnits,
                    body.PolicyId,
                    body.StoreId,
                    body.OpportunityId,
                    body.ListPriceMinorUnits,
                    body.DiscountPercent,
                    body.SuggestedQuantity <= 0 ? 1 : body.SuggestedQuantity),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.Write);

        admin.MapPost("offers/{id:guid}/action", async (Guid id, ActionBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            string action = (body.Action ?? string.Empty).Trim().ToLowerInvariant();
            Result result = action switch
            {
                "apply" => await sender.Send(new ApplyOfferToCartCommand(id, body.StoreId, body.IdempotencyKey), cancellationToken),
                "approve" => await sender.Send(new ApproveOfferCommand(id), cancellationToken),
                "reject" => await sender.Send(new RejectOfferCommand(id), cancellationToken),
                "expire" => await sender.Send(new ExpireOfferCommand(id), cancellationToken),
                _ => Result.Failure(SalesAiErrors.InvalidTransition)
            };
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization(Permissions.Write);

        admin.MapPost("briefings", async (BriefingAdminBody body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            string text = string.IsNullOrWhiteSpace(body.Notes) ? body.Title : $"{body.Title}\n{body.Notes}";
            Result<Guid> result = await sender.Send(new WriteBriefingCommand(claims.GetUserId(), body.BriefingDate, text), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.Write);

        admin.MapPost("briefings/{id:guid}/publish", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new PublishBriefingCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write);

        admin.MapPost("briefings/{id:guid}/unpublish", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new UnpublishBriefingCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write);

        admin.MapGet("visits", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListVisitsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.Read);

        admin.MapPost("visits", async (VisitAdminBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            DateTime start = body.ScheduledAtUtc;
            Result<Guid> result = await sender.Send(new ScheduleVisitCommand(body.UserId, body.CustomerId, start, start.AddHours(1)), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.WriteVisits);

        admin.MapPost("visits/{id:guid}/complete", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CompleteVisitCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.WriteVisits);

        admin.MapPost("visits/{id:guid}/cancel", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CancelVisitCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.WriteVisits);

        admin.MapPost("visits/{id:guid}/outreach", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new DispatchVisitOutreachCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.WriteVisits);

        admin.MapPost("visits/{id:guid}/prepare-draft", async (Guid id, DraftPrepAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new PrepareVisitDraftCommand(id, body.BriefingId), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.WriteVisits);
    }

    internal sealed class PolicyAdminBody
    {
        public string Name { get; init; } = string.Empty;
        public string? Code { get; init; }
        public int Priority { get; init; }
        public decimal MaxDiscountPercent { get; init; }
        public int MaxOffersPerDay { get; init; }
    }

    internal sealed class OpportunityAdminBody
    {
        public Guid CustomerId { get; init; }
        public Guid? ProductId { get; init; }
        public string Title { get; init; } = string.Empty;
        public decimal Score { get; init; }
    }

    internal sealed class OfferAdminBody
    {
        public Guid CustomerId { get; init; }
        public Guid? ProductId { get; init; }
        public Guid? PolicyId { get; init; }
        public Guid? StoreId { get; init; }
        public Guid? OpportunityId { get; init; }
        public decimal OfferPriceMinorUnits { get; init; }
        public decimal? ListPriceMinorUnits { get; init; }
        public decimal? DiscountPercent { get; init; }
        public int SuggestedQuantity { get; init; }
    }

    internal sealed class ActionBody
    {
        public string? Action { get; init; }
        public Guid? StoreId { get; init; }
        public string? IdempotencyKey { get; init; }
    }

    internal sealed class BriefingAdminBody
    {
        public DateOnly BriefingDate { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? Notes { get; init; }
    }

    internal sealed class VisitAdminBody
    {
        public Guid UserId { get; init; }
        public Guid? CustomerId { get; init; }
        public DateTime ScheduledAtUtc { get; init; }
    }

    internal sealed class DraftPrepAdminBody
    {
        public Guid? BriefingId { get; init; }
    }
}
