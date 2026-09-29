using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Customers.Queries.ResolveCampaignUsers;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class ResolveCampaignUsers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("campaign-users", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<Guid>> result = await sender.Send(
                new ResolveCampaignUsersQuery(request.CustomerCategoryIds, request.StoreCategoryIds),
                cancellationToken);
            return result.Match(ids => Results.Ok(new { userIds = ids }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
    }
}
