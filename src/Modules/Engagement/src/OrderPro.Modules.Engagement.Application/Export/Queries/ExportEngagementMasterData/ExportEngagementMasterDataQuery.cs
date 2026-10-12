using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Export.Queries.ExportEngagementMasterData;

public sealed record ExportEngagementMasterDataQuery(string Resource, bool ActiveOnly = false)
    : IQuery<EngagementExportResponse>;

public sealed record EngagementExportResponse(string Resource, string Content);
