namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public interface ICustomerRegistrationInquiryStore
{
    Task SaveAsync(CustomerRegistrationInquiryRecord record, TimeSpan ttl, CancellationToken cancellationToken = default);

    Task<CustomerRegistrationInquiryRecord?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid verificationId, CancellationToken cancellationToken = default);
}

public sealed record CustomerRegistrationInquiryRecord(
    Guid VerificationId,
    string Mobile,
    string NationalCode,
    string BirthDate,
    string FirstName,
    string LastName,
    string? Gender,
    string? FatherName,
    string? IdentityNo,
    DateTime ExpiresAtUtc);
