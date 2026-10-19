using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Queries;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class ListConsents : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("marketing-intel/consents", async (
            int? take,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedConsent>> result = await sender.Send(
                new ListConsentsQuery(take ?? 50),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
