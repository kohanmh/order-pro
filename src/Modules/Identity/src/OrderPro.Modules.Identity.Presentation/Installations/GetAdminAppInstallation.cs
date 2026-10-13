using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Installations.Queries.GetAdminAppInstallation;

namespace OrderPro.Modules.Identity.Presentation.Installations;

internal sealed class GetAdminAppInstallation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("app-installations/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<AppInstallationAdminResponse> result =
                await sender.Send(new GetAdminAppInstallationQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<AppInstallationAdminResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
