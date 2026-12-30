using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.Upload.Commands.DeleteTempFile;

namespace OrderPro.Modules.Catalog.Presentation.Upload;

internal sealed class DeleteTempFile : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("catalog/upload", async (
            string path,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new DeleteTempFileCommand(path), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UploadCatalogMedia)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Catalog);
    }
}
