using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetUserDetails : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapGet("{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<UserResponse> result = await sender.Send(new GetUserQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<UserResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
