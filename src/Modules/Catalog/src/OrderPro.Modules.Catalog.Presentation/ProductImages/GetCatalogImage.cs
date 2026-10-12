using OrderPro.Modules.Catalog.Application.Abstractions.Media;

namespace OrderPro.Modules.Catalog.Presentation.ProductImages;

internal sealed class GetCatalogImage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/media/{fileName}", (string fileName, ICatalogImageStore imageStore) =>
        {
            Stream? stream = imageStore.OpenRead(fileName);
            if (stream is null)
            {
                return Results.NotFound();
            }

            return Results.File(stream, ContentType(Path.GetExtension(fileName)));
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.ProductImages);
    }

    private static string ContentType(string extension) => extension.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        _ => "application/octet-stream"
    };
}
