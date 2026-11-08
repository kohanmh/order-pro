using System.Net;
using System.Net.Mail;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IChannelSender
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public NotificationChannel Channel => NotificationChannel.Email;

    public async Task<ChannelSendResult> SendAsync(Delivery delivery, CancellationToken cancellationToken = default)
    {
        EmailOptions settings = options.Value;
        EmailBody? payload = JsonSerializer.Deserialize<EmailBody>(delivery.PayloadJson, Json);
        if (payload is null || !settings.Enabled)
        {
            return new ChannelSendResult(ProviderOutcome.Failed, "email-unconfigured");
        }

        if (string.IsNullOrWhiteSpace(settings.Host))
        {
            logger.LogInformation("Marketing email used the console provider");
            return new ChannelSendResult(ProviderOutcome.Sent);
        }

        try
        {
            using var message = new MailMessage(
                settings.From,
                delivery.Destination,
                payload.Subject,
                payload.Body);
            using var client = new SmtpClient(settings.Host, settings.Port)
            {
                EnableSsl = true,
                Timeout = 15_000,
                Credentials = string.IsNullOrWhiteSpace(settings.UserName)
                    ? CredentialCache.DefaultNetworkCredentials
                    : new NetworkCredential(settings.UserName, settings.Password)
            };
            await client.SendMailAsync(message, cancellationToken);
            return new ChannelSendResult(ProviderOutcome.Sent);
        }
        catch (SmtpException exception) when (exception.StatusCode is SmtpStatusCode.TransactionFailed or SmtpStatusCode.ServiceNotAvailable or SmtpStatusCode.MailboxBusy)
        {
            logger.LogWarning(exception, "Email delivery retryable");
            return new ChannelSendResult(ProviderOutcome.Retry, $"{exception.StatusCode}: {exception.Message}");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ChannelSendResult(ProviderOutcome.Retry, "timeout");
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Email delivery failed");
            return new ChannelSendResult(ProviderOutcome.Failed, exception.Message);
        }
    }

    private sealed record EmailBody(string Subject, string Body);
}

internal sealed class EmailOptions
{
    public const string SectionName = "Notification:Email";

    public bool Enabled { get; init; }
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; } = 587;
    public bool UseSsl { get; init; } = true;
    public string UserName { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string From { get; init; } = "noreply@localhost";
}
