using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;

public sealed record RequestOtpCommand(
    string Mobile,
    string IpAddress) : ICommand<RequestOtpResponse>;
