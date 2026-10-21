using System.Text.Json;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Briefings.Commands.WriteBriefing;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateAdminBriefing : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/sales-ai/briefings", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string body = FirstText(request.Body, request.Title, request.Notes);
            var details = new WriteBriefingDetails
            {
                CreatedBy = request.CreatedById,
                Title = request.Title,
                Notes = request.Notes,
                RevenueTarget = request.RevenueTarget,
                MaxDiscountPercent = request.MaxDiscountPercent,
                PushBrandsJson = ToJsonText(request.PushBrandsJson),
                PushProductIdsJson = ToJsonText(request.PushProductIdsJson),
                MandatoryProductIdsJson = ToJsonText(request.MandatoryProductIdsJson),
                PromoOfWeek = request.PromoOfWeek,
                PriorityCustomerIdsJson = ToJsonText(request.PriorityCustomerIdsJson),
                PriorityStoreIdsJson = ToJsonText(request.PriorityStoreIdsJson),
                IsPublished = request.IsPublished
            };

            Result<Guid> result = await sender.Send(
                new WriteBriefingCommand(request.VisitorUserId, request.BriefingDate, body, details),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public Guid VisitorUserId { get; init; }
        public DateOnly BriefingDate { get; init; }
        public string? Body { get; init; }
        public bool? IsPublished { get; init; }
        public Guid CreatedById { get; init; }
        public JsonElement MandatoryProductIdsJson { get; init; }
        public decimal MaxDiscountPercent { get; init; }
        public string? Notes { get; init; }
        public JsonElement PriorityCustomerIdsJson { get; init; }
        public JsonElement PriorityStoreIdsJson { get; init; }
        public string? PromoOfWeek { get; init; }
        public JsonElement PushBrandsJson { get; init; }
        public JsonElement PushProductIdsJson { get; init; }
        public decimal? RevenueTarget { get; init; }
        public string? Title { get; init; }
    }

    private static string FirstText(params string?[] values)
    {
        foreach (string? value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return string.Empty;
    }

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
