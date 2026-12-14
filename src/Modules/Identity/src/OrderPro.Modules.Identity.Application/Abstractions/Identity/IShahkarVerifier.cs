namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public interface IShahkarVerifier
{
    /// <summary>
    /// Verifies the supplied mobile and national code as a pair.
    /// A successful false result denotes a mismatch.
    /// A failure uses a specific <c>Shahkar.*</c> error so callers can show a distinct message.
    /// </summary>
    Task<Result<bool>> VerifyAsync(
        string mobile,
        string nationalCode,
        CancellationToken cancellationToken);
}
