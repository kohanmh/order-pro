using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserSummary;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetUserSummary : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapGet("{id:guid}/summary", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<UserSummaryResponse> result =
                await sender.Send(new GetUserSummaryQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<UserSummaryResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
