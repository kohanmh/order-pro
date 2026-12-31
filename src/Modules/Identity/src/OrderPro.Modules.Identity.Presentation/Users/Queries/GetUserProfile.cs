using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetUserProfile : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("profile", async (ClaimsPrincipal claims, ISender sender) =>
        {
            Result<UserResponse> result = await sender.Send(new GetUserQuery(claims.GetUserId()));
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<UserResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
