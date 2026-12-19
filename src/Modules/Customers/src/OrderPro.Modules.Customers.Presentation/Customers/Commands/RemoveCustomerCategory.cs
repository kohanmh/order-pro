using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Customers.Commands.RemoveCustomerCategory;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class RemoveCustomerCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("customers/{customerId:guid}/categories/{categoryId:guid}", async (
            Guid customerId,
            Guid categoryId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new RemoveCustomerCategoryCommand(customerId, categoryId),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
