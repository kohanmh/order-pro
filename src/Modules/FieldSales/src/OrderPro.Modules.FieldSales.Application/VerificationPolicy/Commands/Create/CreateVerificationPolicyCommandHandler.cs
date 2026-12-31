using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Verification;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Create;

internal sealed class CreateVerificationPolicyCommandHandler(
    IVisitVerificationPolicyCommandRepository policies,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVerificationPolicyCommand, VisitVerificationPolicyResponse>
{
    public async Task<Result<VisitVerificationPolicyResponse>> Handle(
        CreateVerificationPolicyCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Mode, true, out VerificationMode mode))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.InvalidMode);
        }

        if (request.IsDefault && await policies.HasDefaultAsync(null, cancellationToken))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.DefaultAlreadyExists);
        }

        Result<VisitVerificationPolicy> create = VisitVerificationPolicy.Create(
            request.Name,
            request.GpsEnabled,
            request.GpsMaxDistanceMeters,
            request.NfcEnabled,
            request.QrEnabled,
            mode,
            request.AllowSupervisorOverride,
            request.IsDefault,
            clock.UtcNow);
        if (create.IsFailure)
        {
            return Result.Failure<VisitVerificationPolicyResponse>(create.Error);
        }

        VisitVerificationPolicy policy = create.Value;
        if (await policies.IsNameTakenAsync(policy.Name, null, cancellationToken))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.NameAlreadyExists);
        }

        policies.Add(policy);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            VerificationErrors.NameAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VisitVerificationPolicyResponse>(save.Error)
            : VerificationPolicyMapper.Map(policy);
    }
}
