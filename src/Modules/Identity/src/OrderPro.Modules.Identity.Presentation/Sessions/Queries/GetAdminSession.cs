using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSession;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;

namespace OrderPro.Modules.Identity.Presentation.Session;

internal sealed class GetAdminSession : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("sessions/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SessionAdminItemResponse> result =
                await sender.Send(new GetAdminSessionQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<SessionAdminItemResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
