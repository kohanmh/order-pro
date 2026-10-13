using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Commands;
using OrderPro.Modules.SalesAi.Domain;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class SalesAiEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("sales-ai/policies", async (PolicyBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateSalesPolicyCommand(body.Name, body.RuleJson), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/opportunities", async (OpportunityBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new OpenSalesOpportunityCommand(body.CustomerId, body.ProductId, body.Title, body.Score), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/opportunities/{id:guid}/accept", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new AcceptOpportunityCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/opportunities/{id:guid}/dismiss", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new DismissOpportunityCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/offers", async (OfferBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new ProposeOfferCommand(body.CustomerId, body.ProductId, body.Amount), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/offers/{id:guid}/accept", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new AcceptOfferCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/offers/{id:guid}/expire", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ExpireOfferCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPut("sales-ai/briefings", async (BriefingBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new WriteBriefingCommand(body.VisitorUserId, body.BriefingDate, body.Body), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/visits", async (VisitBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new ScheduleVisitCommand(body.VisitorUserId, body.CustomerId, body.StartsAtUtc, body.EndsAtUtc), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.WriteVisits).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/visits/{id:guid}/complete", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CompleteVisitCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.WriteVisits).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/visits/{id:guid}/cancel", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CancelVisitCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.WriteVisits).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapGet("sales-ai/roi", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<SalesRoi> result = await sender.Send(new GetSalesRoiQuery(), cancellationToken);
            return result.Match(roi => Results.Ok(new { acceptedOffers = roi.AcceptedOffers, acceptedAmount = roi.AcceptedAmount }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.Read).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapGet("sales-ai/visits", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedVisit>> result = await sender.Send(new ListVisitsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.Read).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/offers/{id:guid}/request-approval", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new RequestOfferApprovalCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/offers/{id:guid}/approve", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ApproveOfferCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ApproveOffers).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/offers/{id:guid}/reject", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new RejectOfferCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ApproveOffers).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/briefings/{id:guid}/publish", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new PublishBriefingCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/briefings/{id:guid}/unpublish", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new UnpublishBriefingCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.Write).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/visits/{id:guid}/prepare-draft", async (Guid id, DraftPrepBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new PrepareVisitDraftCommand(id, body.BriefingId), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.WriteVisits).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);

        app.MapPost("sales-ai/visits/{id:guid}/outreach", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new DispatchVisitOutreachCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.WriteVisits).HasApiVersion(ApiVersions.V1).WithTags(Tags.SalesAi);
    }

    internal sealed class PolicyBody
    {
        public string Name { get; init; } = string.Empty;
        public string? RuleJson { get; init; }
    }

    internal sealed class OpportunityBody
    {
        public Guid CustomerId { get; init; }
        public Guid? ProductId { get; init; }
        public string Title { get; init; } = string.Empty;
        public decimal Score { get; init; }
    }

    internal sealed class OfferBody
    {
        public Guid CustomerId { get; init; }
        public Guid ProductId { get; init; }
        public decimal Amount { get; init; }
    }

    internal sealed class BriefingBody
    {
        public Guid VisitorUserId { get; init; }
        public DateOnly BriefingDate { get; init; }
        public string Body { get; init; } = string.Empty;
    }

    internal sealed class VisitBody
    {
        public Guid VisitorUserId { get; init; }
        public Guid? CustomerId { get; init; }
        public DateTime StartsAtUtc { get; init; }
        public DateTime EndsAtUtc { get; init; }
    }

    internal sealed class DraftPrepBody
    {
        public Guid? BriefingId { get; init; }
    }
}
