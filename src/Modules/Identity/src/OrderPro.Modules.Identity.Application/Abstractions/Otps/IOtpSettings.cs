namespace OrderPro.Modules.Identity.Application.Abstractions.Otps;

public interface IOtpSettings
{
    OtpOptions Current { get; }
}
