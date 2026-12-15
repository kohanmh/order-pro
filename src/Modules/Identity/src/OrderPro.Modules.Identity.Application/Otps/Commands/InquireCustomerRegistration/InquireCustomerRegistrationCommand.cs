namespace OrderPro.Modules.Identity.Application.Otps.Commands.InquireCustomerRegistration;

public sealed record InquireCustomerRegistrationCommand(
    string Mobile,
    string NationalCode,
    string BirthDate) : ICommand<InquireCustomerRegistrationResponse>;

public sealed record InquireCustomerRegistrationResponse(
    string FirstName,
    string LastName,
    string? Gender,
    string? FatherName,
    string? IdentityNo,
    Guid VerificationId);
