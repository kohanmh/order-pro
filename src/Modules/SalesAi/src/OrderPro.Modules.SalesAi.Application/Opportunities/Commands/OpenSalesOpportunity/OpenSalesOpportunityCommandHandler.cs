using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.OpenSalesOpportunity;

internal sealed class OpenSalesOpportunityCommandHandler(
    ISalesOpportunityCommandRepository opportunities, ISalesDecisionCommandRepository decisions,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogProductClient catalog) : ICommandHandler<OpenSalesOpportunityCommand, Guid>
{
    public async Task<Result<Guid>> Handle(OpenSalesOpportunityCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        Result productCheck = await SalesOpportunityCommandSupport.EnsureProductOrderableAsync(
            decisions,
            unitOfWork,
            catalog,
            request.CustomerId,
            request.ProductId,
            now,
            cancellationToken);
        if (productCheck.IsFailure)
        {
            return Result.Failure<Guid>(productCheck.Error);
        }

        Result<OpportunityType> type = SalesOpportunityCommandSupport.ParseOpportunityType(
            request.OpportunityType,
            OpportunityType.CrossSell);
        if (type.IsFailure)
        {
            return Result.Failure<Guid>(type.Error);
        }

        Result<SalesOpportunity> created = SalesOpportunity.Open(
            request.CustomerId,
            request.ProductId,
            request.Title,
            request.Score,
            now,
            request.StoreId,
            request.UserId,
            type.Value,
            request.Reason,
            request.MetadataJson,
            request.ExpiresAtUtc,
            request.Source);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        opportunities.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
