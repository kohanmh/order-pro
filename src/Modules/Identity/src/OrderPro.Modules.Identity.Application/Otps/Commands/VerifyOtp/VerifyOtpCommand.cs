using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;

public sealed record VerifyOtpCommand(
    string Mobile,
    string Code,
    Guid DeviceId,
    string? DeviceName,
    string IpAddress,
    string UserAgent) : ICommand<VerifyOtpResponse>;

public sealed record VerifyOtpResponse(bool DevicePending, Guid UserId);
