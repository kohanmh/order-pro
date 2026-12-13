using OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.StartCustomerRegistration;

public sealed record StartCustomerRegistrationCommand(
    string Mobile, string NationalCode, string FirstName, string LastName, string Email, string IpAddress)
    : ICommand<RequestOtpResponse>;
