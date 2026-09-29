namespace OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;

public sealed record RequestOtpResponse(string Message, int ExpiresIn, int OtpLength);
