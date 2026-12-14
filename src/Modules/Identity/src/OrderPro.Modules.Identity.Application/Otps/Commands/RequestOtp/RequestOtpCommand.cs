using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;

public sealed record RequestOtpCommand(
    string Mobile,
    string IpAddress,
    OtpPurpose Purpose = OtpPurpose.Login,
    bool DetectCustomerRegistration = false) : ICommand<RequestOtpResponse>;
