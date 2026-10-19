using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.UpdateSalesOpportunity;

public sealed record UpdateSalesOpportunityCommand(
    Guid Id,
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
    DateTime? ExpiresAtUtc = null) : ICommand;
