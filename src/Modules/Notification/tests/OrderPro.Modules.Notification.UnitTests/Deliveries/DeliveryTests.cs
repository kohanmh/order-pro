using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.UnitTests.Deliveries;

public sealed class DeliveryTests
{
    [Fact]
    public void Create_sms_requires_destination_payload_and_idempotency_key()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(Delivery.Create(NotificationChannel.Sms, null, null, " ", "{}", "c", "key", now).IsFailure);
        Assert.True(Delivery.Create(NotificationChannel.Sms, null, null, "09123456789", " ", "c", "key", now).IsFailure);
        Assert.True(Delivery.Create(NotificationChannel.Sms, null, null, "09123456789", "{}", "c", " ", now).IsFailure);

        Delivery delivery = Delivery.Create(
            NotificationChannel.Sms,
            null,
            null,
            "09123456789",
            """{"kind":"Otp","message":"code","code":"123456"}""",
            "corr",
            "otp-1",
            now).Value;

        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Equal(now, delivery.NextAttemptAtUtc);
        Assert.Equal(NotificationPurpose.Marketing, delivery.Purpose);
        Assert.Equal("09****89", Delivery.MaskDestination("09123456789"));
    }

    [Fact]
    public void Claim_and_apply_retry_until_max_attempts()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Delivery delivery = Delivery.Create(
            NotificationChannel.Email,
            Guid.NewGuid(),
            null,
            "user@example.com",
            """{"subject":"hi","body":"there"}""",
            null,
            "email-1",
            now).Value;

        Assert.True(delivery.Claim(now).IsSuccess);
        delivery.Apply(ProviderOutcome.Retry, now, "timeout");
        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Equal(now.AddSeconds(60), delivery.NextAttemptAtUtc);

        DateTime second = now.AddMinutes(2);
        Assert.True(delivery.Claim(second).IsSuccess);
        delivery.Apply(ProviderOutcome.Retry, second, "timeout");
        Assert.Equal(second.AddSeconds(120), delivery.NextAttemptAtUtc);

        DateTime third = second.AddMinutes(3);
        Assert.True(delivery.Claim(third).IsSuccess);
        delivery.Apply(ProviderOutcome.Retry, third, "timeout");
        Assert.Equal(DeliveryStatus.Failed, delivery.Status);
        Assert.Null(delivery.NextAttemptAtUtc);
        Assert.True(delivery.Claim(third).IsFailure);
    }

    [Fact]
    public void Claim_does_not_increment_attempt_when_already_sending()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Delivery delivery = Delivery.Create(
            NotificationChannel.Sms,
            null,
            null,
            "09123456789",
            "{}",
            null,
            "sms-claim-once",
            now).Value;

        Assert.True(delivery.Claim(now).IsSuccess);
        Assert.Equal(1, delivery.AttemptCount);
        Assert.Equal(DeliveryStatus.Sending, delivery.Status);

        Assert.True(delivery.Claim(now.AddMinutes(1)).IsSuccess);
        Assert.Equal(1, delivery.AttemptCount);
        Assert.Equal(DeliveryStatus.Sending, delivery.Status);
    }

    [Fact]
    public void Apply_sent_and_gone_are_terminal()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Delivery sent = Delivery.Create(
            NotificationChannel.Sms,
            null,
            null,
            "09123456789",
            "{}",
            null,
            "sms-sent",
            now).Value;
        Assert.True(sent.Claim(now).IsSuccess);
        sent.Apply(ProviderOutcome.Sent, now, null);
        Assert.Equal(DeliveryStatus.Sent, sent.Status);

        Delivery gone = Delivery.Create(
            NotificationChannel.Sms,
            null,
            null,
            "09123456789",
            "{}",
            null,
            "sms-gone",
            now).Value;
        Assert.True(gone.Claim(now).IsSuccess);
        gone.Apply(ProviderOutcome.Gone, now, "unsubscribed");
        Assert.Equal(DeliveryStatus.Failed, gone.Status);
    }

    [Fact]
    public void Apply_stores_last_error_up_to_max_length()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Delivery delivery = Delivery.Create(
            NotificationChannel.Sms,
            null,
            null,
            "09123456789",
            "{}",
            null,
            "sms-last-error",
            now).Value;
        Assert.True(delivery.Claim(now).IsSuccess);

        string error = new string('x', Delivery.MaxLastErrorLength + 25);
        delivery.Apply(ProviderOutcome.Failed, now, error);

        Assert.Equal(Delivery.MaxLastErrorLength, delivery.LastError!.Length);
        Assert.Equal(error[..Delivery.MaxLastErrorLength], delivery.LastError);
    }
}
