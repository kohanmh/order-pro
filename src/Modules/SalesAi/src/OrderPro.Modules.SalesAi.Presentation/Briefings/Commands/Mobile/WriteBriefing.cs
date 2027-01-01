using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Briefings.Commands.WriteBriefing;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class WriteBriefing : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("sales-ai/briefings", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new WriteBriefingCommand(request.VisitorUserId, request.BriefingDate, request.Body),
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
        public string Body { get; init; } = string.Empty;
    }
}
