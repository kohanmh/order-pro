namespace OrderPro.Modules.Identity.Domain.Otps;

public interface IOtpRepository
{
    Task<int> CountSendsSinceAsync(string? mobile, string? ipAddress, DateTime sinceUtc, CancellationToken cancellationToken = default);
    void InsertSend(OtpSend send);
    Task InvalidateOpenAsync(string mobile, CancellationToken cancellationToken = default);
    Task InvalidateRegistrationAsync(string mobile, CancellationToken cancellationToken);
    void Insert(OtpCode code);
    Task<OtpCode?> GetCurrentAsync(string mobile, DateTime nowUtc, CancellationToken cancellationToken = default);
    Task<OtpCode?> GetCurrentRegistrationAsync(string mobile, DateTime nowUtc, CancellationToken cancellationToken);
    Task<int> ConsumeAsync(Guid id, string codeHash, DateTime nowUtc, CancellationToken cancellationToken = default);
    void InsertAttempt(OtpVerifyAttempt attempt);
    Task<int> CountAttemptsAsync(Guid? otpCodeId, string? ipAddress, bool hasChallenge, DateTime? sinceUtc, CancellationToken cancellationToken = default);
}
