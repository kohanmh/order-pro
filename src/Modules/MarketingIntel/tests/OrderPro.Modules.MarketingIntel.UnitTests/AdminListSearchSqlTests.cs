using OrderPro.Modules.MarketingIntel.Application.Audit.Queries;
using OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.ListCampaigns;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListAdminContentDrafts;
using OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;
using OrderPro.Modules.MarketingIntel.Application.Experiments.Queries.ListExperiments;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;
using OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourneys;
using OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModels;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignAssignments;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignExecutions;
using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScores;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetAdminSegmentMemberships;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries;

namespace OrderPro.Modules.MarketingIntel.UnitTests;

public sealed class AdminListSearchSqlTests
{
    [Fact]
    public void Events_search_displayed_text_and_foreign_names_before_take()
    {
        string source = Source("Events", "Queries", "ListEvents", "ListEventsQueryHandler.cs");
        Assert.Contains(nameof(ListEventsQuery.SearchTerm), PropertyNames<ListEventsQuery>());
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchStoreIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@EventType IS NULL OR e.Name = @EventType", source, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (@Take)", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY e.OccurredAtUtc DESC, e.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Consents_search_user_and_displayed_fields_with_shared_count()
    {
        string source = Source("Consents", "Queries", "ListConsents", "ListConsentsQueryHandler.cs");
        Assert.Contains(nameof(ListConsentsQuery.SearchTerm), PropertyNames<ListConsentsQuery>());
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.Destination) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.Purpose) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.Channel) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.Decision) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY c.RecordedAtUtc DESC, c.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Webhooks_search_name_and_destination()
    {
        string source = Source("Webhooks", "Queries", "ListWebhooks", "ListWebhooksQueryHandler.cs");
        Assert.Contains(nameof(ListWebhooksQuery.SearchTerm), PropertyNames<ListWebhooksQuery>());
        Assert.Contains("LOWER(w.Name) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(w.Url) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY w.Name, w.Id", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Rfm_search_segment_label_and_customer_name()
    {
        string source = Source("Rfm", "Queries", "ListRfm", "ListRfmQueryHandler.cs");
        Assert.Contains(nameof(ListRfmQuery.SearchTerm), PropertyNames<ListRfmQuery>());
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(r.SegmentLabel) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasCustomerMatch = 1 AND r.CustomerId IN @CustomerIds", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY r.ComputedAtUtc DESC, r.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Feature_snapshots_search_version_ids_and_customer_name()
    {
        string source = Source("FeatureSnapshots", "Queries", "GetFeatureSnapshots", "GetFeatureSnapshotsQueryHandler.cs");
        Assert.Contains(nameof(GetFeatureSnapshotsQuery.SearchTerm), PropertyNames<GetFeatureSnapshotsQuery>());
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(s.Version) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), s.UserId) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY s.SnapshotAtUtc DESC, s.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Segment_memberships_search_ids_and_reason()
    {
        string source = Source("SegmentMemberships", "Queries", "GetAdminSegmentMemberships", "GetAdminSegmentMembershipsQueryHandler.cs");
        Assert.Contains(nameof(GetAdminSegmentMembershipsQuery.SearchTerm), PropertyNames<GetAdminSegmentMembershipsQuery>());
        Assert.Contains("CONVERT(nvarchar(36), m.SegmentId) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(m.Reason) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(s.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY m.AddedAtUtc DESC, m.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Segments_search_keeps_name_and_adds_owner()
    {
        string source = Source("Segments", "Queries", "GetAdminSegments", "GetAdminSegmentsQueryHandler.cs");
        Assert.Contains(nameof(GetAdminSegmentsQuery.SearchTerm), PropertyNames<GetAdminSegmentsQuery>());
        Assert.Contains("LOWER(s.Name) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@HasUserMatch = 1 AND s.OwnerId IN @UserIds", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {filters}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY s.CreatedAtUtc DESC, s.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Campaigns_search_title_channel_status_and_segment_name()
    {
        string source = Source("Campaigns", "Queries", "ListCampaigns", "ListCampaignsQueryHandler.cs");
        Assert.Contains(nameof(ListCampaignsQuery.SearchTerm), PropertyNames<ListCampaignsQuery>());
        Assert.Contains("LOWER(c.Title) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.Channel) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.Status) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(s.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY c.UpdatedAtUtc DESC, c.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Assignments_and_executions_search_displayed_labels()
    {
        string assignments = Source("Operational", "Queries", "ListCampaignAssignments", "ListOperationalCampaignAssignmentsQueryHandler.cs");
        string executions = Source("Operational", "Queries", "ListCampaignExecutions", "ListOperationalCampaignExecutionsQueryHandler.cs");
        Assert.Contains(nameof(ListOperationalCampaignAssignmentsQuery.SearchTerm), PropertyNames<ListOperationalCampaignAssignmentsQuery>());
        Assert.Contains(nameof(ListOperationalCampaignExecutionsQuery.SearchTerm), PropertyNames<ListOperationalCampaignExecutionsQuery>());
        Assert.Contains("SearchUserIdsAsync(search", assignments, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", assignments, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), a.UserId) LIKE N'%' + @Search + N'%'", assignments, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(c.Title, N'')) LIKE N'%' + LOWER(@Search) + N'%'", assignments, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (200)", assignments, StringComparison.Ordinal);
        Assert.Contains("LOWER(e.Status) LIKE N'%' + LOWER(@Search) + N'%'", executions, StringComparison.Ordinal);
        Assert.Contains("LOWER(e.SkipReason) LIKE N'%' + LOWER(@Search) + N'%'", executions, StringComparison.Ordinal);
        Assert.Contains("ORDER BY e.UpdatedAtUtc DESC, e.Id DESC", executions, StringComparison.Ordinal);
    }

    [Fact]
    public void Blacklist_search_destination_reason_and_user()
    {
        string source = Source("Blacklist", "Queries", "ListBlacklistQueryHandler.cs");
        Assert.Contains(nameof(ListBlacklistQuery.SearchTerm), PropertyNames<ListBlacklistQuery>());
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(b.Destination) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(b.Reason) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY b.CreatedAtUtc DESC, b.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Journeys_and_runs_search_displayed_names_and_status()
    {
        string journeys = Source("Journeys", "Queries", "GetJourneys", "GetJourneysQueryHandler.cs");
        string runs = Source("JourneyRuns", "Queries", "ListJourneyRuns", "ListJourneyRunsQueryHandler.cs");
        Assert.Contains(nameof(GetJourneysQuery.SearchTerm), PropertyNames<GetJourneysQuery>());
        Assert.Contains(nameof(ListJourneyRunsQuery.SearchTerm), PropertyNames<ListJourneyRunsQuery>());
        Assert.Contains("LOWER(j.Name) LIKE N'%' + LOWER(@Search) + N'%'", journeys, StringComparison.Ordinal);
        Assert.Contains("LOWER(j.TriggerType) LIKE N'%' + LOWER(@Search) + N'%'", journeys, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", journeys, StringComparison.Ordinal);
        Assert.Contains("SearchUserIdsAsync(search", runs, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", runs, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(j.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'", runs, StringComparison.Ordinal);
        Assert.Contains("LOWER(r.Status) LIKE N'%' + LOWER(@Search) + N'%'", runs, StringComparison.Ordinal);
        Assert.Contains("ORDER BY r.UpdatedAtUtc DESC, r.Id DESC", runs, StringComparison.Ordinal);
    }

    [Fact]
    public void Experiments_content_models_scores_and_audit_search_displayed_text()
    {
        string experiments = Source("Experiments", "Queries", "ListExperiments", "ListExperimentsQueryHandler.cs");
        string content = Source("ContentDrafts", "Queries", "ListAdminContentDrafts", "ListAdminContentDraftsQueryHandler.cs");
        string models = Source("Models", "Queries", "GetModels", "GetModelsQueryHandler.cs");
        string scores = Source("Scores", "Queries", "GetScores", "GetScoresQueryHandler.cs");
        string audit = Source("Audit", "Queries", "ListAuditQueryHandler.cs");
        Assert.Contains(nameof(ListExperimentsQuery.SearchTerm), PropertyNames<ListExperimentsQuery>());
        Assert.Contains(nameof(ListAdminContentDraftsQuery.SearchTerm), PropertyNames<ListAdminContentDraftsQuery>());
        Assert.Contains(nameof(GetModelsQuery.SearchTerm), PropertyNames<GetModelsQuery>());
        Assert.Contains(nameof(GetScoresQuery.SearchTerm), PropertyNames<GetScoresQuery>());
        Assert.Contains(nameof(ListAuditQuery.SearchTerm), PropertyNames<ListAuditQuery>());
        Assert.Contains("LOWER(e.Name) LIKE N'%' + LOWER(@Search) + N'%'", experiments, StringComparison.Ordinal);
        Assert.Contains("LOWER(d.Title) LIKE N'%' + LOWER(@Search) + N'%'", content, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(c.Title, N'')) LIKE N'%' + LOWER(@Search) + N'%'", content, StringComparison.Ordinal);
        Assert.Contains("SearchUserIdsAsync(search", content, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", content, StringComparison.Ordinal);
        Assert.Contains("LOWER(m.Name) LIKE N'%' + LOWER(@Search) + N'%'", models, StringComparison.Ordinal);
        Assert.Contains("LOWER(m.Status) LIKE N'%' + LOWER(@Search) + N'%'", models, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", scores, StringComparison.Ordinal);
        Assert.Contains("LOWER(s.ScoreName) LIKE N'%' + LOWER(@Search) + N'%'", scores, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (@Take)", audit, StringComparison.Ordinal);
        Assert.Contains("LOWER(a.Action) LIKE N'%' + LOWER(@Search) + N'%'", audit, StringComparison.Ordinal);
        Assert.Contains("LOWER(a.Subject) LIKE N'%' + LOWER(@Search) + N'%'", audit, StringComparison.Ordinal);
    }

    [Fact]
    public void Mobile_consents_forward_search()
    {
        Assert.Contains(nameof(ListMobileConsentsQuery.SearchTerm), PropertyNames<ListMobileConsentsQuery>());

        string consents = Source("Consents", "Queries", "ListMobileConsentsQueryHandler.cs");

        Assert.Contains("c.UserId = @UserId", consents, StringComparison.Ordinal);
        Assert.Contains("item.Purpose.Contains(term", consents, StringComparison.Ordinal);
        Assert.Contains("item.Status.Contains(term", consents, StringComparison.Ordinal);
        Assert.Contains("term.Length == 0", consents, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "MarketingIntel", "src", "OrderPro.Modules.MarketingIntel.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                string concept = relativeParts[0];
                if (relativeParts[^1].Contains("CampaignAssignments", StringComparison.Ordinal))
                {
                    concept = "CampaignAssignments";
                }
                else if (relativeParts[^1].Contains("CampaignExecutions", StringComparison.Ordinal))
                {
                    concept = "CampaignExecutions";
                }

                string repository = Path.Combine(dir.FullName, "src", "Modules", "MarketingIntel", "src",
                    "OrderPro.Modules.MarketingIntel.Infrastructure", concept, "Queries", $"{concept}QueryRepository.cs");
                return File.ReadAllText(candidate) + File.ReadAllText(repository);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
