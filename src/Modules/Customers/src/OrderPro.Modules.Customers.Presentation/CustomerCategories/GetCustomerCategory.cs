using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.Get;
using MediatR;

namespace OrderPro.Modules.Customers.Presentation.CustomerCategories;

internal sealed class GetCustomerCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customer-categories/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CustomerCategoryDetailResponse> result =
                await sender.Send(new GetCustomerCategoryQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.MasterData)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CustomerCategories);
    }
}
