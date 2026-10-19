using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.OpenSalesOpportunity;

public sealed record OpenSalesOpportunityCommand(
    Guid CustomerId,
    Guid? ProductId,
    string Title,
    decimal Score,
    Guid? StoreId = null,
    Guid? UserId = null,
    string? Reason = null,
    string? Source = null,
    string? OpportunityType = null,
    string? MetadataJson = null,
    DateTime? ExpiresAtUtc = null) : ICommand<Guid>;
