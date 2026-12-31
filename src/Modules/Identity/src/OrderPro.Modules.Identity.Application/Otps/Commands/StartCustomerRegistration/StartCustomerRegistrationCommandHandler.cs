using MediatR;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.StartCustomerRegistration;

internal sealed class StartCustomerRegistrationCommandHandler(
    IUserCommandRepository users,
    IIdentityProviderService identity,
    IEncryptionService encryption,
    IOtpSettings options,
    ICustomerRegistrationSettings registrationSettings,
    ICustomerRegistrationInquiryStore inquiryStore,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ISender sender) : ICommandHandler<StartCustomerRegistrationCommand, RequestOtpResponse>
{
    public async Task<Result<RequestOtpResponse>> Handle(
        StartCustomerRegistrationCommand request,
        CancellationToken cancellationToken)
    {
        Result<string> normalized = IranianMobile.Normalize(request.Mobile);
        if (normalized.IsFailure)
        {
            return Result.Failure<RequestOtpResponse>(normalized.Error);
        }

        string mobile = normalized.Value;
        string nationalCode = IranianMobile.TranslateDigits(request.NationalCode).Trim();
        if (nationalCode.Length != 10 || nationalCode.Any(character => !char.IsAsciiDigit(character)))
        {
            return Result.Failure<RequestOtpResponse>(CustomerRegistrationErrors.InvalidNationalCode);
        }

        string pepper = options.Current.Pepper;
        if (string.IsNullOrWhiteSpace(pepper))
        {
            return Result.Failure<RequestOtpResponse>(OtpErrors.SmsUnavailable);
        }

        if (!Guid.TryParse(request.VerificationId.Trim(), out Guid verificationId) || verificationId == Guid.Empty)
        {
            return Result.Failure<RequestOtpResponse>(CustomerRegistrationErrors.InvalidVerificationId);
        }

        string email = CustomerRegistrationEmail.Build(mobile, registrationSettings.EmailDomain);
        string proof = OtpCodeHasher.Hash(pepper, $"customer-registration:{mobile}:{nationalCode}");
        User? user = await users.GetByMobileAsync(mobile, cancellationToken);
        DateTime now = clock.UtcNow;

        if (user is not null)
        {
            if (user.Status != UserStatus.PendingCustomerMobileVerification
                || !string.Equals(user.RegistrationProof, proof, StringComparison.Ordinal))
            {
                return Result.Failure<RequestOtpResponse>(
                    Error.Conflict("Registration.MobileUnavailable", "ثبت نام با این شماره ممکن نیست."));
            }

            if (user.CanConfirmCustomerMobile(now))
            {
                return await SendCodeAsync(mobile, request.IpAddress, cancellationToken);
            }
        }
        else if (await users.IsEmailTakenAsync(email, cancellationToken: cancellationToken))
        {
            return Result.Failure<RequestOtpResponse>(
                Error.Conflict("Registration.EmailUnavailable", "ثبت نام با این ایمیل ممکن نیست."));
        }

        CustomerRegistrationInquiryRecord? inquiry = await inquiryStore.GetAsync(verificationId, cancellationToken);
        if (inquiry is null || inquiry.ExpiresAtUtc <= now)
        {
            return Result.Failure<RequestOtpResponse>(
                inquiry is null
                    ? CustomerRegistrationErrors.InquiryRequired
                    : CustomerRegistrationErrors.InquiryExpired);
        }

        if (!string.Equals(inquiry.Mobile, mobile, StringComparison.Ordinal)
            || !string.Equals(inquiry.NationalCode, nationalCode, StringComparison.Ordinal))
        {
            return Result.Failure<RequestOtpResponse>(CustomerRegistrationErrors.InquiryMismatch);
        }

        now = clock.UtcNow;
        DateTime expires = now.AddHours(24);
        if (user is null)
        {
            string firstName = inquiry.FirstName;
            string lastName = inquiry.LastName;
            string password = $"Aa1!{OtpCodeHasher.Hash(pepper, $"keycloak-credential:{mobile}:{email.ToLowerInvariant()}")}";
            Result<string> provisioned = await identity.RegisterUserAsync(
                new UserModel(
                    Guid.NewGuid(),
                    mobile,
                    email,
                    password,
                    firstName,
                    lastName,
                    EmailVerified: false,
                    Enabled: false,
                    RegistrationUsername: email),
                cancellationToken);
            if (provisioned.IsFailure)
            {
                return Result.Failure<RequestOtpResponse>(provisioned.Error);
            }

            if (!Guid.TryParse(provisioned.Value, out Guid userId) || userId == Guid.Empty)
            {
                return Result.Failure<RequestOtpResponse>(IdentityProviderErrors.IdentityProviderUnavailable);
            }

            var pending = User.CreatePendingCustomer(
                userId, firstName, lastName, email, mobile, encryption.Encrypt(password), proof, expires, now, email);
            Result saved = await SavePendingAsync(pending, cancellationToken);
            if (saved.Error == UserErrors.RegistrationPersistenceConflict)
            {
                saved = await SavePendingAsync(pending, cancellationToken);
            }

            if (saved.IsFailure)
            {
                return Result.Failure<RequestOtpResponse>(saved.Error);
            }

            await inquiryStore.RemoveAsync(verificationId, cancellationToken);
            return await SendCodeAsync(mobile, request.IpAddress, cancellationToken);
        }

        user.RenewCustomerRegistration(expires, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await SendCodeAsync(mobile, request.IpAddress, cancellationToken);
    }

    private Task<Result> SavePendingAsync(User pending, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteRegistrationAsync(async ct =>
        {
            User? saved = await users.GetByMobileAsync(pending.Mobile, ct);
            if (saved is not null)
            {
                return saved.Id == pending.Id
                    && saved.Status == UserStatus.PendingCustomerMobileVerification
                    && string.Equals(saved.RegistrationProof, pending.RegistrationProof, StringComparison.Ordinal)
                    ? Result.Success()
                    : Result.Failure(Error.Conflict("Registration.MobileUnavailable", "ثبت نام با این شماره ممکن نیست."));
            }

            users.Add(pending);
            return Result.Success();
        }, cancellationToken);

    private Task<Result<RequestOtpResponse>> SendCodeAsync(string mobile, string ip, CancellationToken cancellationToken) =>
        sender.Send(new RequestOtpCommand(mobile, ip, OtpPurpose.CustomerRegistration), cancellationToken);
}
