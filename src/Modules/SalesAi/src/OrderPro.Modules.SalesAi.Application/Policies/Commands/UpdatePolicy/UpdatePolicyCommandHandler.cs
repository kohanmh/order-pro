using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies.Commands.UpdatePolicy;

internal sealed class UpdatePolicyCommandHandler(ISalesPolicyCommandRepository policyRepository, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<UpdatePolicyCommand>
{
    public async Task<Result> Handle(UpdatePolicyCommand request, CancellationToken cancellationToken)
    {
        SalesPolicy? policy = await policyRepository.GetByIdAsync(request.Id, cancellationToken);
        if (policy is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result updated = policy.Update(
            request.Name,
            clock.UtcNow,
            SalesPolicyFieldsMapper.ToMutation(request.Fields, request.RuleJson));
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
