using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.UpdateSalesOpportunity;

internal sealed class UpdateSalesOpportunityCommandHandler(
    ISalesOpportunityCommandRepository opportunities, ISalesDecisionCommandRepository decisions,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogProductClient catalog) : ICommandHandler<UpdateSalesOpportunityCommand>
{
    public async Task<Result> Handle(UpdateSalesOpportunityCommand request, CancellationToken cancellationToken)
    {
        SalesOpportunity? opportunity = await opportunities.GetByIdAsync(request.Id, cancellationToken);
        if (opportunity is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result productCheck = await SalesOpportunityCommandSupport.EnsureProductOrderableAsync(
            decisions,
            unitOfWork,
            catalog,
            request.CustomerId,
            request.ProductId,
            clock.UtcNow,
            cancellationToken);
        if (productCheck.IsFailure)
        {
            return productCheck;
        }

        Result<OpportunityType> type = SalesOpportunityCommandSupport.ParseOpportunityType(
            request.OpportunityType,
            opportunity.OpportunityType);
        if (type.IsFailure)
        {
            return Result.Failure(type.Error);
        }

        Result updated = opportunity.Update(
            request.CustomerId,
            request.ProductId,
            request.Title,
            request.Score,
            request.StoreId,
            request.UserId,
            type.Value,
            request.Reason,
            request.MetadataJson,
            request.ExpiresAtUtc,
            request.Source);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
