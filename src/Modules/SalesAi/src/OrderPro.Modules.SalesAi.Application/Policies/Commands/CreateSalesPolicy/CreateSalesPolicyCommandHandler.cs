using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies.Commands.CreateSalesPolicy;

internal sealed class CreateSalesPolicyCommandHandler(ISalesPolicyCommandRepository policyRepository, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateSalesPolicyCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateSalesPolicyCommand request, CancellationToken cancellationToken)
    {
        Result<SalesPolicy> created = SalesPolicy.Create(
            request.Name,
            request.RuleJson,
            clock.UtcNow,
            SalesPolicyFieldsMapper.ToMutation(request.Fields, request.RuleJson));
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        policyRepository.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
