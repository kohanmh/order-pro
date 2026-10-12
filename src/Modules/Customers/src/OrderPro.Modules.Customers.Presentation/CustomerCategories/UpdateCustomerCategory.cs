using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Update;
using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.CustomerCategories;

internal sealed class UpdateCustomerCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("customer-categories/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateCustomerCategoryCommand(
                id,
                request.Name,
                request.Slug,
                request.Description,
                request.Color,
                request.SortOrder,
                request.IsActive,
                request.RowVersion,
                request.IdempotencyKey);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(
                () => Results.NoContent(),
                ApiResults.Problem
            );
        })
        .RequireAuthorization(Permissions.MasterData)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CustomerCategories);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Slug { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string Color { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public bool IsActive { get; init; } = true;
        public string? RowVersion { get; init; }
        public string? IdempotencyKey { get; init; }
    }
}
