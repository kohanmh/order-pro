using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.UpdateBriefing;

internal sealed class UpdateBriefingCommandHandler(IDailySalesBriefingCommandRepository briefings, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<UpdateBriefingCommand>
{
    public async Task<Result> Handle(UpdateBriefingCommand request, CancellationToken cancellationToken)
    {
        DailySalesBriefing? briefing = await briefings.GetByIdAsync(request.Id, cancellationToken);
        if (briefing is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result updated = briefing.Update(
            request.VisitorUserId,
            request.BriefingDate,
            request.Body,
            clock.UtcNow,
            new DailySalesBriefingDetails
            {
                CreatedBy = request.Details.CreatedBy,
                Title = request.Details.Title,
                Notes = request.Details.Notes,
                RevenueTarget = request.Details.RevenueTarget,
                MaxDiscountPercent = request.Details.MaxDiscountPercent,
                PushBrandsJson = request.Details.PushBrandsJson,
                PushProductIdsJson = request.Details.PushProductIdsJson,
                MandatoryProductIdsJson = request.Details.MandatoryProductIdsJson,
                PromoOfWeek = request.Details.PromoOfWeek,
                PriorityCustomerIdsJson = request.Details.PriorityCustomerIdsJson,
                PriorityStoreIdsJson = request.Details.PriorityStoreIdsJson,
                IsPublished = request.Details.IsPublished
            });
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
