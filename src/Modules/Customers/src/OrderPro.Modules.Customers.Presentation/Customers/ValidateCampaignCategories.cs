using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Queries.ValidateCampaignCategories;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class ValidateCampaignCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("campaign-category-validation", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CampaignCategoryValidationResponse> result = await sender.Send(
                new ValidateCampaignCategoriesQuery(request.CustomerCategoryIds, request.StoreCategoryIds),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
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
