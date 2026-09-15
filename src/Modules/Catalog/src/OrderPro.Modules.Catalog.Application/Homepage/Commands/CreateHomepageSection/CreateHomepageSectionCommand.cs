using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.CreateHomepageSection;

public sealed record CreateHomepageSectionCommand(
    string Title,
    string DisplayType,
    int MaxProducts,
    string IdempotencyKey,
    Guid? CategoryId = null,
    int SortOrder = 0,
    bool IsActive = true,
    DateTime? StartsAtUtc = null,
    DateTime? EndsAtUtc = null,
    IReadOnlyList<Guid>? ProductIds = null,
    IReadOnlyList<Guid>? CustomerIds = null,
    IReadOnlyList<Guid>? CustomerCategoryIds = null,
    IReadOnlyList<Guid>? StoreCategoryIds = null) : ICommand<Guid>;
