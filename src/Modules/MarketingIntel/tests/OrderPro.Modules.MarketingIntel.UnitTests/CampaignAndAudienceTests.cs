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
        var ownerId = Guid.Parse("3f1a2b4c-5d6e-7788-99aa-bbccddeeff00");
        SegmentDefinition segment = SegmentDefinition.Create(
            "vip",
            """{"logic":"and"}""",
            now,
            ownerId,
            3,
            "top buyers").Value;
        Assert.Equal(ownerId, segment.OwnerId);
        Assert.Equal(3, segment.Version);
        Assert.Equal("top buyers", segment.Description);
        Assert.Equal("""{"logic":"and"}""", segment.RuleJson);
        DateTime later = now.AddMinutes(1);
        Assert.True(segment.Update(
            "vip-2",
            """{"logic":"or"}""",
            later,
            ownerId,
            4,
            "updated",
            false).IsSuccess);
        Assert.Equal("vip-2", segment.Name);
        Assert.Equal("updated", segment.Description);
        Assert.Equal(ownerId, segment.OwnerId);
        Assert.Equal("""{"logic":"or"}""", segment.RuleJson);
        Assert.Equal(4, segment.Version);
        Assert.False(segment.IsActive);
        Assert.Equal(later, segment.UpdatedAtUtc);
        Assert.True(SegmentMembership.Add(Guid.Empty, Guid.NewGuid(), now).IsFailure);
        SegmentMembership membership = SegmentMembership.Add(
            segment.Id,
            ownerId,
            now,
            ownerId,
            "manual",
            later,
            later.AddDays(1)).Value;
        Assert.True(membership.Update(segment.Id, ownerId, null, "edited", now, null).IsSuccess);
        Assert.Equal("edited", membership.Reason);
        Assert.Null(membership.ValidToUtc);
        Assert.True(JourneyDefinition.Create("welcome", null, now).IsSuccess);
        ExperimentDefinition experiment = ExperimentDefinition.Create("ab", "lift", now).Value;
        Assert.True(experiment.Update("ab-2", "new hypothesis", ownerId, "conversion", "churn").IsSuccess);
        Assert.Equal("ab-2", experiment.Name);
        Assert.Equal("new hypothesis", experiment.Hypothesis);
        Assert.Equal(ownerId, experiment.CampaignId);
        Assert.True(experiment.Transition("start").IsSuccess);
        Assert.Equal("running", experiment.Status);
        Assert.True(experiment.Transition("nope").IsFailure);
        Assert.True(CustomerScore.Record(Guid.Empty, "churn_score", 1m, now).IsFailure);
        Assert.True(CustomerScore.Record(Guid.NewGuid(), "churn_score", 0.4m, now).IsSuccess);
    }

    [Fact]
    public void Campaign_rejects_negative_budget_and_invalid_conversion_window()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(IntelCampaign.Create(
            "Promo", null, IntelChannel.Sms, null, 0.1m, 0.2m, 2, 72, "t", "b", null, null, null, now,
            budgetLimit: -1).IsFailure);
        Assert.True(IntelCampaign.Create(
            "Promo", null, IntelChannel.Sms, null, 0.1m, 0.2m, 2, 72, "t", "b", null, null, null, now,
            conversionWindowDays: 0).IsFailure);
        IntelCampaign campaign = IntelCampaign.Create(
            "Promo", null, IntelChannel.Email, null, 0.1m, 0.2m, 2, 72, "t", "b", null, null, null, now,
            budgetLimit: 10, costPerMessage: 2, conversionWindowDays: 14).Value;
        Assert.Equal(10m, campaign.BudgetLimit);
        campaign.RecordMessageCost();
        Assert.Equal(2m, campaign.BudgetSpent);
        Assert.True(campaign.UpdateDraft("Promo", null, null, 0.1m, 0.2m, 2, 72, "t", "b", null, null, null, now).IsSuccess);
        Assert.True(campaign.Submit(now).IsSuccess);
        Assert.True(campaign.UpdateDraft("x", null, null, 0.1m, 0.2m, 2, 72, "t", "b", null, null, null, now).IsFailure);
    }

    [Fact]
    public void Consent_model_and_content_draft_behave_as_specified()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var consent = ConsentRecord.Record(Guid.NewGuid(), "a@b.c", IntelChannel.Sms, ConsentDecision.Granted, now);
        Assert.Equal(ConsentPurpose.Marketing, consent.Purpose);
        Assert.Equal(now, consent.GrantedAtUtc);
        Assert.Null(consent.RevokedAtUtc);
        consent.ApplyDecision(ConsentDecision.Denied, now.AddMinutes(1));
        Assert.Equal(now.AddMinutes(1), consent.RevokedAtUtc);
        DateTime updatedAt = now.AddMinutes(2);
        Assert.True(consent.Update(
            consent.UserId,
            Guid.NewGuid(),
            "b@c.d",
            IntelChannel.Email,
            ConsentDecision.Granted,
            ConsentPurpose.Analytics,
            "admin",
            "note",
            updatedAt).IsSuccess);
        Assert.Equal("admin", consent.Source);
        Assert.Equal("note", consent.Notes);
        Assert.Equal(updatedAt, consent.GrantedAtUtc);

        ContentDraft draft = ContentDraft.Create(Guid.NewGuid(), "hello", "body", now).Value;
        Assert.True(draft.Update(draft.CampaignId, "hello-2", "edited", """["flag"]""").IsSuccess);
        Assert.Equal("hello-2", draft.Title);
        Assert.Equal("edited", draft.Body);
        Assert.False(draft.Approved);
        Assert.True(draft.Approve(Guid.NewGuid(), now).IsSuccess);
        Assert.True(draft.Approved);
        Assert.True(draft.Approve(Guid.NewGuid(), now).IsSuccess);

        ModelRegistry model = ModelRegistry.Register("churn", "v1", "{}", "{}", null, null, now).Value;
        Assert.Equal("draft", model.Status);
    }

    [Fact]
    public void Send_gates_return_django_skip_reasons()
    {
        Assert.Equal(CampaignSendGates.Control, CampaignSendGates.EvaluateSkipReason(true, false, true, null, 1, null, 1, true, null, 0, 0, 0, 2, false));
        Assert.Equal(CampaignSendGates.Blacklist, CampaignSendGates.EvaluateSkipReason(false, true, true, null, 1, null, 1, true, null, 0, 0, 0, 2, false));
        Assert.Equal(CampaignSendGates.NoConsent, CampaignSendGates.EvaluateSkipReason(false, false, false, null, 1, null, 1, true, null, 0, 0, 0, 2, false));
        Assert.Equal(CampaignSendGates.ScoreThreshold, CampaignSendGates.EvaluateSkipReason(false, false, true, 0.4m, null, null, 1, true, null, 0, 0, 0, 2, false));
        Assert.Equal(CampaignSendGates.OutOfStock, CampaignSendGates.EvaluateSkipReason(false, false, true, null, 1, null, 1, false, null, 0, 0, 0, 2, false));
        Assert.Equal(CampaignSendGates.BudgetExhausted, CampaignSendGates.EvaluateSkipReason(false, false, true, null, 1, null, 1, true, 10, 9, 2, 0, 2, false));
        Assert.Equal(CampaignSendGates.FrequencyCap, CampaignSendGates.EvaluateSkipReason(false, false, true, null, 1, null, 1, true, null, 0, 0, 2, 2, false));
        Assert.Equal(CampaignSendGates.KillSwitch, CampaignSendGates.EvaluateSkipReason(false, false, true, null, 1, null, 1, true, null, 0, 0, 0, 2, true));
        Assert.Null(CampaignSendGates.EvaluateSkipReason(false, false, true, 0.2m, 0.5m, 0.1m, 0.4m, true, 100, 0, 1, 0, 2, false));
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
