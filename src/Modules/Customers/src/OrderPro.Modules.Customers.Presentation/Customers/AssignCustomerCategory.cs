using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class AssignCustomerCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customers/{customerId:guid}/categories/{categoryId:guid}", async (
            Guid customerId,
            Guid categoryId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new AssignCustomerCategoryCommand(customerId, categoryId),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
