using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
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
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string text = string.IsNullOrWhiteSpace(request.Notes) ? request.Title : $"{request.Title}\n{request.Notes}";
            Result<Guid> result = await sender.Send(new WriteBriefingCommand(claims.GetUserId(), request.BriefingDate, text), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public DateOnly BriefingDate { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? Notes { get; init; }
    }
}
