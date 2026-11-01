using OrderPro.Modules.FieldSales.Domain.Planning;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class StrictFieldSalesModelMigrationTests
{
    private static readonly DateOnly Saturday = new(2026, 8, 8);

    [Fact]
    public void RoutePolicyWinsOverDefault()
    {
        VisitVerificationPolicy own = FieldSalesFactory.Policy(qr: true, gps: false);
        VisitVerificationPolicy fallback = FieldSalesFactory.Policy(distance: 300);
        Assert.Same(own, FieldSalesFactory.Value(VerificationPolicyResolution.Resolve(own, fallback, DateTime.UtcNow)));
    }

    [Fact]
    public void FreshInstallGetsUsablePolicy() =>
        Assert.True(FieldSalesFactory.Value(VerificationPolicyResolution.Resolve(null, null, DateTime.UtcNow)).GpsEnabled);

    [Fact]
    public void OnlyOneDefaultPolicyIsAllowed() => Assert.False(VerificationPolicyResolution.CanCreate(true, true));

    [Fact]
    public void ManyNondefaultPoliciesAreAllowed() => Assert.True(VerificationPolicyResolution.CanCreate(true, false));

    [Fact]
    public void PolicyCarriesEverySwitch()
    {
        VisitVerificationPolicy policy = FieldSalesFactory.Policy(
            "strict",
            gps: true,
            distance: 80,
            nfc: true,
            qr: true,
            mode: VerificationMode.All,
            supervisor: false);
        Assert.True(policy.GpsEnabled && policy.NfcEnabled && policy.QrEnabled);
        Assert.Equal(VerificationMode.All, policy.Mode);
        Assert.Equal(80, policy.GpsMaxDistanceMeters);
        Assert.False(policy.AllowSupervisorOverride);
    }

    [Fact]
    public void WeekdayZeroIsSaturday()
    {
        RouteSchedule schedule = FieldSalesFactory.Schedule(0);
        Assert.True(schedule.OccursOn(Saturday));
        Assert.False(schedule.OccursOn(Saturday.AddDays(1)));
    }

    [Fact]
    public void EveryWeekdayMapsCorrectly()
    {
        for (int i = 0; i < 7; i++)
        {
            Assert.True(FieldSalesFactory.Schedule(i).OccursOn(Saturday.AddDays(i)));
        }
    }

    [Fact]
    public void WeeklyRhythmFiresEveryWeek()
    {
        RouteSchedule schedule = FieldSalesFactory.Schedule(0);
        Assert.All(Enumerable.Range(0, 4), week => Assert.True(schedule.OccursOn(Saturday.AddDays(week * 7))));
    }

    [Fact]
    public void FortnightlyRhythmAlternates()
    {
        int week = System.Globalization.ISOWeek.GetWeekOfYear(Saturday.ToDateTime(TimeOnly.MinValue));
        RouteSchedule schedule = FieldSalesFactory.Schedule(0, 2, week % 2);
        bool[] values = Enumerable.Range(0, 4).Select(i => schedule.OccursOn(Saturday.AddDays(i * 7))).ToArray();
        Assert.Equal(2, values.Count(v => v));
        Assert.Equal(2, values.Count(v => !v));
    }

    [Fact]
    public void FortnightHalvesNeverCollide()
    {
        int week = System.Globalization.ISOWeek.GetWeekOfYear(Saturday.ToDateTime(TimeOnly.MinValue));
        RouteSchedule a = FieldSalesFactory.Schedule(0, 2, week % 2);
        RouteSchedule b = FieldSalesFactory.Schedule(0, 2, (week + 1) % 2);
        for (int i = 0; i < 6; i++)
        {
            Assert.NotEqual(a.OccursOn(Saturday.AddDays(i * 7)), b.OccursOn(Saturday.AddDays(i * 7)));
        }
    }

    [Fact]
    public void InactiveScheduleNeverFires()
    {
        RouteSchedule schedule = FieldSalesFactory.Schedule(0);
        schedule.Archive();
        Assert.False(schedule.OccursOn(Saturday));
    }

    [Fact]
    public void OffsetMustBeInsideCycle() =>
        Assert.True(RouteSchedule.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            0,
            2,
            2,
            true,
            new DateOnly(2000, 1, 1),
            null).IsFailure);

    [Fact]
    public void DuplicateTourHasSameUniquenessKey()
    {
        var routeId = Guid.NewGuid();
        var visitorId = Guid.NewGuid();
        Assert.Equal(
            new RouteScheduleUniquenessKey(routeId, visitorId, 1, 0),
            new RouteScheduleUniquenessKey(routeId, visitorId, 1, 0));
    }

    [Fact]
    public void StoreAppearsOncePerRoute()
    {
        var routeId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        Assert.Equal(new RouteStoreUniquenessKey(routeId, storeId), new RouteStoreUniquenessKey(routeId, storeId));
    }

    [Fact]
    public void StoreMayBelongToSeveralRoutes()
    {
        var storeId = Guid.NewGuid();
        Assert.NotEqual(
            new RouteStoreUniquenessKey(Guid.NewGuid(), storeId),
            new RouteStoreUniquenessKey(Guid.NewGuid(), storeId));
    }

    [Fact]
    public void OneVisitPerVisitorStoreDay()
    {
        var visitorId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        Assert.Equal(
            new RouteVisitUniquenessKey(visitorId, storeId, Saturday),
            new RouteVisitUniquenessKey(visitorId, storeId, Saturday));
    }

    [Fact]
    public void SameStoreAnotherDayIsSeparateVisit()
    {
        var visitorId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        Assert.NotEqual(
            new RouteVisitUniquenessKey(visitorId, storeId, Saturday),
            new RouteVisitUniquenessKey(visitorId, storeId, Saturday.AddDays(7)));
    }

    [Fact]
    public void ApplyVerificationRecordsSuccess()
    {
        (VisitVerificationResult result, RouteVisit visit) = Verify(new VisitEvidence(35.7001m, 51.4001m, null, null, null));
        Assert.True(visit.CheckIn(result, 35.7001m, 51.4001m, DateTime.UtcNow).IsSuccess);
        Assert.Equal("verified", visit.Verification);
        Assert.Equal("gps", visit.VerificationStrength);
        Assert.NotNull(visit.CheckInDistanceMeters);
        Assert.NotNull(visit.StartedAtUtc);
    }

    [Fact]
    public void ApplyVerificationRecordsFailureReasons()
    {
        (VisitVerificationResult result, RouteVisit visit) = Verify(new VisitEvidence(35.75m, 51.4m, null, null, null));
        Assert.True(visit.CheckIn(result, 35.75m, 51.4m, DateTime.UtcNow).IsSuccess);
        Assert.Equal("unverified", visit.Verification);
        Assert.Contains("reasons", visit.VerificationDetail, StringComparison.Ordinal);
        Assert.True(visit.CheckInDistanceMeters > 5000);
    }

    [Fact]
    public void NoSignalsIsNotRequired()
    {
        VisitVerificationPolicy policy = FieldSalesFactory.Policy(gps: false);
        RouteStore stop = FieldSalesFactory.Stop();
        VisitVerificationResult result = VisitVerificationEngine.Evaluate(
            policy,
            stop,
            new VisitEvidence(null, null, null, null, null));
        Assert.Equal("not_required", result.Status);
    }

    [Fact]
    public void SecondVerificationKeepsFirstStart()
    {
        (VisitVerificationResult result, RouteVisit visit) = Verify(new VisitEvidence(null, null, null, null, null));
        DateTime first = DateTime.UtcNow;
        Assert.True(visit.CheckIn(result, null, null, first).IsSuccess);
        Assert.True(visit.CheckIn(result, null, null, first.AddMinutes(1)).IsSuccess);
        Assert.Equal(first, visit.StartedAtUtc);
    }

    [Fact]
    public void VerificationDetailSurvivesRoundTrip()
    {
        (VisitVerificationResult result, RouteVisit visit) = Verify(new VisitEvidence(null, null, null, null, null));
        Assert.True(visit.CheckIn(result, null, null, DateTime.UtcNow).IsSuccess);
        Assert.Equal(result.DetailJson, visit.VerificationDetail);
    }

    [Fact]
    public void VisitorProfileGrantsNoCustomerMembership() =>
        Assert.False(VisitorRouteAccessPolicy.Resolve(true, []).IsCustomerMember);

    [Fact]
    public void SupervisorIsOptionalAndSelfReferential()
    {
        VisitorProfile boss = FieldSalesFactory.Visitor(code: "V1");
        VisitorProfile junior = FieldSalesFactory.Visitor(code: "V2", supervisorId: boss.Id);
        Assert.Equal(boss.Id, junior.SupervisorId);
    }

    [Fact]
    public void VisitorCodesAreUniqueWithinTenant()
    {
        VisitorProfile profile = FieldSalesFactory.Visitor(code: "v1");
        Assert.Equal("V1", profile.Code);
    }

    private static (VisitVerificationResult, RouteVisit) Verify(VisitEvidence evidence)
    {
        RouteStore stop = FieldSalesFactory.Stop(nfcTagUid: "TAG", qrCode: "QR");
        VisitVerificationResult result = VisitVerificationEngine.Evaluate(FieldSalesFactory.Policy(), stop, evidence);
        RouteVisit visit = FieldSalesFactory.PlanVisit(
            routeId: stop.RouteId,
            storeId: stop.StoreId,
            customerId: stop.CustomerId,
            date: Saturday,
            sequence: 0,
            clientKey: "k");
        return (result, visit);
    }
}
