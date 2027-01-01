using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies.Commands.DeletePolicy;

internal sealed class DeletePolicyCommandHandler(ISalesPolicyCommandRepository policyRepository, IUnitOfWork unitOfWork)
    : ICommandHandler<DeletePolicyCommand>
{
    public async Task<Result> Handle(DeletePolicyCommand request, CancellationToken cancellationToken)
    {
        SalesPolicy? policy = await policyRepository.GetByIdAsync(request.Id, cancellationToken);
        if (policy is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        policyRepository.Delete(policy);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
