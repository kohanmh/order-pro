using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetUsersByIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapPost("by-ids", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<UserLookupResponse>> result =
                await sender.Send(new GetUsersByIdsQuery(request.Ids ?? []), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        });
    }

    internal sealed record Request(IReadOnlyList<Guid>? Ids);
}
