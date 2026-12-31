using System;
using System.Collections.Generic;
using System.Text;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Verification;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Update;

internal sealed class UpdateVerificationPolicyCommandHandler(
    IVisitVerificationPolicyCommandRepository policies,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVerificationPolicyCommand, VisitVerificationPolicyResponse>
{
    public async Task<Result<VisitVerificationPolicyResponse>> Handle(
        UpdateVerificationPolicyCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Mode, true, out VerificationMode mode))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.InvalidMode);
        }

        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<VisitVerificationPolicyResponse>(version.Error);
        }

        VisitVerificationPolicy? policy = await policies.GetByIdAsync(request.PolicyId, cancellationToken);
        if (policy is null)
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.NotFound(request.PolicyId));
        }

        if (request.IsDefault && await policies.HasDefaultAsync(policy.Id, cancellationToken))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.DefaultAlreadyExists);
        }

        Result configured = policy.Configure(
            request.Name,
            request.GpsEnabled,
            request.GpsMaxDistanceMeters,
            request.NfcEnabled,
            request.QrEnabled,
            mode,
            request.AllowSupervisorOverride,
            request.IsDefault,
            clock.UtcNow);
        if (configured.IsFailure)
        {
            return Result.Failure<VisitVerificationPolicyResponse>(configured.Error);
        }

        if (await policies.IsNameTakenAsync(policy.Name, policy.Id, cancellationToken))
        {
            return Result.Failure<VisitVerificationPolicyResponse>(VerificationErrors.NameAlreadyExists);
        }

        policies.SetOriginalRowVersion(policy, version.Value);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            VerificationErrors.NameAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VisitVerificationPolicyResponse>(save.Error)
            : VerificationPolicyMapper.Map(policy);
    }
}
