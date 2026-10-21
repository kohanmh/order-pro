using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Briefings.Commands.UpdateBriefing;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class UpdateAdminBriefing : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/sales-ai/briefings/{id:guid}", async (
            Guid id,
            UpdateBriefing.Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(UpdateBriefing.ToCommand(id, request), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
