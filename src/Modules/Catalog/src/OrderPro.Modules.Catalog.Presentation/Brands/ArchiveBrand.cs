using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Brands.Commands.ArchiveBrand;

namespace OrderPro.Modules.Catalog.Presentation.Brands;

internal sealed class ArchiveBrand : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("catalog/admin/brands/{id:guid}", async (
            Guid id,
            string? idempotencyKey,
            string? rowVersion,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new ArchiveBrandCommand(
                Id: id,
                RowVersion: rowVersion ?? string.Empty,
                IdempotencyKey: idempotencyKey ?? string.Empty);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DeleteBrands)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Brands);
    }
}
