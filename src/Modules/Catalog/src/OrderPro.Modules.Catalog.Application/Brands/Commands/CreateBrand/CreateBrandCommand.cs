using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.CreateBrand;

public sealed record CreateBrandCommand(
    string Name,
    string Slug,
    string IdempotencyKey,
    string? LatinName = null,
    byte[]? ImageContent = null,
    string? ImageFileName = null,
    string? ImageContentType = null,
    int Priority = 0,
    bool IsActive = true,
    bool IsFavourite = false) : ICommand<Guid>;
