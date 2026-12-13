using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;
using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;

public sealed record VerifyOtpCommand(
    string ClientId,
    string Mobile,
    string Code,
    Guid? DeviceId,
    string? DeviceName,
    string IpAddress,
    string UserAgent,
    OtpPurpose Purpose = OtpPurpose.Login,
    string? RegistrationNationalCode = null) : ICommand<VerifyOtpResponse>;

public sealed record VerifyOtpResponse(
    bool DevicePending,
    Guid UserId,
    UserLoginResponse? Tokens);
