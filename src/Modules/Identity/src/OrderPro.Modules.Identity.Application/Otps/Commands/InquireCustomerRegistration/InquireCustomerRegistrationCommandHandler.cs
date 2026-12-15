using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.InquireCustomerRegistration;

internal sealed class InquireCustomerRegistrationCommandHandler(
    IShahkarVerifier shahkar,
    IIdentityInquiry identityInquiry,
    ICustomerRegistrationInquiryStore inquiryStore,
    ICustomerRegistrationSettings registrationSettings,
    IDateTimeProvider clock) : ICommandHandler<InquireCustomerRegistrationCommand, InquireCustomerRegistrationResponse>
{
    public async Task<Result<InquireCustomerRegistrationResponse>> Handle(
        InquireCustomerRegistrationCommand request,
        CancellationToken cancellationToken)
    {
        Result<string> normalizedMobile = IranianMobile.Normalize(request.Mobile);
        if (normalizedMobile.IsFailure)
        {
            return Result.Failure<InquireCustomerRegistrationResponse>(normalizedMobile.Error);
        }

        string mobile = normalizedMobile.Value;
        string nationalCode = IranianMobile.TranslateDigits(request.NationalCode).Trim();
        if (nationalCode.Length != 10 || nationalCode.Any(character => !char.IsAsciiDigit(character)))
        {
            return Result.Failure<InquireCustomerRegistrationResponse>(CustomerRegistrationErrors.InvalidNationalCode);
        }

        Result<string> birthDate = JalaliBirthDate.Normalize(request.BirthDate, clock.UtcNow);
        if (birthDate.IsFailure)
        {
            return Result.Failure<InquireCustomerRegistrationResponse>(birthDate.Error);
        }

        Result<bool> shahkarResult = await shahkar.VerifyAsync(mobile, nationalCode, cancellationToken);
        if (shahkarResult.IsFailure)
        {
            return Result.Failure<InquireCustomerRegistrationResponse>(shahkarResult.Error);
        }

        if (!shahkarResult.Value)
        {
            return Result.Failure<InquireCustomerRegistrationResponse>(CustomerRegistrationErrors.ShahkarMismatch);
        }

        Result<IdentityInquiryResult> identity = await identityInquiry.InquireAsync(
            nationalCode, birthDate.Value, cancellationToken);
        if (identity.IsFailure)
        {
            return Result.Failure<InquireCustomerRegistrationResponse>(MapIdentityFailure(identity.Error));
        }

        IdentityInquiryResult row = identity.Value;
        if (string.IsNullOrWhiteSpace(row.FirstName) || string.IsNullOrWhiteSpace(row.LastName))
        {
            return Result.Failure<InquireCustomerRegistrationResponse>(CustomerRegistrationErrors.IdentityUnavailable);
        }

        Result death = EvaluateDeathStatus(row.DeathStatus, registrationSettings.AliveDeathStatusValue);
        if (death.IsFailure)
        {
            return Result.Failure<InquireCustomerRegistrationResponse>(death.Error);
        }

        var verificationId = Guid.NewGuid();
        DateTime now = clock.UtcNow;
        TimeSpan ttl = registrationSettings.InquiryTtl;
        string identityNo = NullIfWhiteSpace(row.IdentityNo) ?? nationalCode;
        var record = new CustomerRegistrationInquiryRecord(
            verificationId,
            mobile,
            nationalCode,
            birthDate.Value,
            row.FirstName.Trim(),
            row.LastName.Trim(),
            NullIfWhiteSpace(row.Gender),
            NullIfWhiteSpace(row.FatherName),
            identityNo,
            now.Add(ttl));

        await inquiryStore.SaveAsync(record, ttl, cancellationToken);

        return new InquireCustomerRegistrationResponse(
            record.FirstName,
            record.LastName,
            record.Gender,
            record.FatherName,
            record.IdentityNo,
            verificationId);
    }

    internal static Result EvaluateDeathStatus(string? deathStatus, string aliveValue)
    {
        if (string.IsNullOrWhiteSpace(deathStatus))
        {
            return Result.Failure(CustomerRegistrationErrors.IdentityUnavailable);
        }

        string status = deathStatus.Trim();
        if (string.Equals(status, aliveValue, StringComparison.Ordinal))
        {
            return Result.Success();
        }

        // Only treat explicit deceased markers as death; unknown values are not announced as deceased.
        if (IsConfirmedDeceased(status))
        {
            return Result.Failure(CustomerRegistrationErrors.PersonDeceased);
        }

        return Result.Failure(CustomerRegistrationErrors.IdentityUnavailable);
    }

    private static bool IsConfirmedDeceased(string status) =>
        status.Contains("فوت", StringComparison.Ordinal)
        || status.Contains("متوفی", StringComparison.Ordinal)
        || status.Contains("مرده", StringComparison.Ordinal)
        || status.Equals("dead", StringComparison.OrdinalIgnoreCase)
        || status.Equals("deceased", StringComparison.OrdinalIgnoreCase);

    private static Error MapIdentityFailure(Error error) =>
        error.Code switch
        {
            "IdentityInquiry.NotFound" or "IdentityInquiry.InvalidResponse" => CustomerRegistrationErrors.IdentityUnavailable,
            _ => error
        };

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
