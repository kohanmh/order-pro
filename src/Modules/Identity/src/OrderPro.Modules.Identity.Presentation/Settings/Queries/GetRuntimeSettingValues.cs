using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Settings.Get;

namespace OrderPro.Modules.Identity.Presentation.Settings;

internal sealed class GetRuntimeSettingValues : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("identity/runtime-settings/values", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyDictionary<string, string>> result = await sender.Send(
                new GetRuntimeSettingValuesQuery(request.Keys ?? []),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyDictionary<string, string>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);
    }

    internal sealed record Request(IReadOnlyList<string>? Keys);
}
