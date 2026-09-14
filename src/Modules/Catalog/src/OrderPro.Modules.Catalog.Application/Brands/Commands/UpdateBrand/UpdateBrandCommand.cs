using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.UpdateBrand;

public sealed record UpdateBrandCommand(
    Guid Id,
    string Name,
    string Slug,
    bool IsActive,
    bool IsFavourite,
    int Priority,
    string RowVersion,
    string IdempotencyKey,
    string? LatinName = null,
    string? ImagePath = null) : ICommand;
