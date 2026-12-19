using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class AssignCustomerCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customers/{customerId:guid}/categories", async (
            Guid customerId,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new AssignCustomerCategoryCommand(customerId, request.CategoryIds ?? []),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
    }
}
