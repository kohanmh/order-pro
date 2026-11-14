using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Commands.ImportProducts;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Catalog.Infrastructure.PublicApi;

internal sealed class CatalogApi(ISender sender, ILogger<CatalogApi> logger) : ICatalogApi
{
    public async Task<ImportCatalogProductsResponse> ImportProductsAsync(
        ImportCatalogProductsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportCatalogProductsResponse([]);
        }

        Result<ImportProductsResult> result = await sender.Send(
            new ImportProductsCommand(
                [.. request.Items.Select(item => new ImportProductItem(
                    Id: item.Id,
                    Action: item.Action,
                    IdempotencyKey: item.IdempotencyKey,
                    Name: item.Name,
                    Slug: item.Slug,
                    Sku: item.Sku,
                    Unit: ProductUnitParser.ToCanonicalName(item.Unit),
                    MinOrderQuantity: item.MinOrderQuantity,
                    MaxOrderQuantity: item.MaxOrderQuantity,
                    PackSize: item.PackSize,
                    PiecesPerCarton: item.PiecesPerCarton,
                    Price: item.Price,
                    Barcode: item.Barcode,
                    Description: item.Description,
                    IsActive: item.IsActive,
                    IsFeatured: item.IsFeatured,
                    SortOrder: item.SortOrder,
                    OutsourceId: item.OutsourceId))]),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError("CatalogApi ImportProductsAsync failed: {ErrorCode} - {ErrorMessage}",result.Error.Code,result.Error.Description);
            }

            return new ImportCatalogProductsResponse(
                [.. request.Items.Select(item => new ImportCatalogProductItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportCatalogProductsResponse(
            [.. result.Value.Results.Select(item => new ImportCatalogProductItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }
}
