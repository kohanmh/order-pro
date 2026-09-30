using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.UnitTests;

public sealed class CampaignAndAudienceTests
{
    [Fact]
    public void Campaign_lifecycle_blocks_launch_when_channel_is_killed()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(IntelCampaign.Create(" ", null, IntelChannel.Sms, null, 0.1m, 0.2m, 2, 72, "t", "b", null, null, null, now).IsFailure);
        Assert.True(IntelCampaign.Create("Promo", null, IntelChannel.Sms, null, 1.1m, 0.2m, 2, 72, "t", "b", null, null, null, now).IsFailure);

        IntelCampaign campaign = IntelCampaign.Create(
            "Promo",
            "winback",
            IntelChannel.Sms,
            null,
            0.1m,
            0.2m,
            0,
            0,
            "hello",
            "body",
            null,
            null,
            Guid.NewGuid(),
            now).Value;

        Assert.Equal(2, campaign.FrequencyCapCount);
        Assert.Equal(72, campaign.FrequencyCapHours);
        Assert.True(campaign.Submit(now).IsSuccess);
        Assert.True(campaign.Approve(Guid.NewGuid(), now).IsSuccess);
        Assert.True(campaign.Launch(now, true).IsFailure);
        Assert.Equal(MarketingIntelErrors.ChannelBlocked, campaign.Launch(now, true).Error);
        Assert.True(campaign.Launch(now, false).IsSuccess);
        Assert.Equal(CampaignStatus.Running, campaign.Status);
        Assert.True(campaign.Stop(now).IsSuccess);
        Assert.True(campaign.KillRequested);
    }

    [Fact]
    public void KillSwitch_blocks_matching_channel_or_all()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var sms = KillSwitch.Create(KillScope.Sms, true, now);
        var off = KillSwitch.Create(KillScope.Email, false, now);

        Assert.True(KillSwitch.Blocks(IntelChannel.Sms, [sms, off]));
        Assert.False(KillSwitch.Blocks(IntelChannel.Push, [sms, off]));
        Assert.True(KillSwitch.Blocks(IntelChannel.Push, [KillSwitch.Create(KillScope.All, true, now)]));
    }

    [Fact]
    public void Segment_journey_experiment_and_score_validate_input()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(SegmentDefinition.Create(" ", "{}", now).IsFailure);
        Assert.True(JourneyDefinition.Create("welcome", null, now).IsSuccess);
        ExperimentDefinition experiment = ExperimentDefinition.Create("ab", "lift", now).Value;
        Assert.True(experiment.Transition("start").IsSuccess);
        Assert.Equal("running", experiment.Status);
        Assert.True(experiment.Transition("nope").IsFailure);
        Assert.True(CustomerScore.Record(Guid.Empty, "churn_score", 1m, now).IsFailure);
        Assert.True(CustomerScore.Record(Guid.NewGuid(), "churn_score", 0.4m, now).IsSuccess);
    }

    [Fact]
    public void Webhook_requires_public_https()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(OutboundWebhook.Create("hook", "http://example.com/hook", "secret", null, now).IsFailure);
        Assert.True(OutboundWebhook.Create("hook", "https://127.0.0.1/hook", "secret", null, now).IsFailure);
        Assert.True(OutboundWebhook.Create("hook", "https://hooks.example.com/hook", "secret", "[]", now).IsSuccess);
    }
}
