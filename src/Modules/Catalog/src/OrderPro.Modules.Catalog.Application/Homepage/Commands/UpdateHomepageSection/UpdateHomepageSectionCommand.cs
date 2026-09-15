using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.UpdateHomepageSection;

public sealed record UpdateHomepageSectionCommand(
    Guid Id,
    string Title,
    string DisplayType,
    int MaxProducts,
    string IdempotencyKey,
    string RowVersion,
    Guid? CategoryId = null,
    int SortOrder = 0,
    bool IsActive = true,
    DateTime? StartsAtUtc = null,
    DateTime? EndsAtUtc = null,
    IReadOnlyList<Guid>? ProductIds = null,
    IReadOnlyList<Guid>? CustomerIds = null,
    IReadOnlyList<Guid>? CustomerCategoryIds = null,
    IReadOnlyList<Guid>? StoreCategoryIds = null) : ICommand;
