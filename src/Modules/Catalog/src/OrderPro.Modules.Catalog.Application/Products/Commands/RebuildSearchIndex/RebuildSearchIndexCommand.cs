using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.RebuildSearchIndex;

public sealed record RebuildSearchIndexCommand(
    bool Apply,
    int Limit) : ICommand<SearchIndexMaintenanceResponse>;

public sealed record SearchIndexMaintenanceResponse(int Candidates, int Changed, bool Applied);
