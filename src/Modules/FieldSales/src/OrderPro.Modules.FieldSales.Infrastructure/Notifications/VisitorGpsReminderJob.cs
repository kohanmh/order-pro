using System.Data.Common;
using System.Globalization;
using Dapper;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Notifications;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.GenerateDaily;
using Quartz;

namespace OrderPro.Modules.FieldSales.Infrastructure.Notifications;

[DisallowConcurrentExecution]
internal sealed class VisitorGpsReminderJob(
    IDbConnectionFactory dbConnectionFactory,
    IVisitorGpsReminderNotifier notifier,
    ISender sender,
    IDateTimeProvider clock,
    IDateTimeZoneConverter timeZone,
    IOptions<VisitorGpsReminderOptions> options,
    ILogger<VisitorGpsReminderJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        VisitorGpsReminderOptions settings = options.Value;
        if (!settings.Enabled
            || !TimeOnly.TryParseExact(
                settings.StartLocalTime,
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out TimeOnly startTime)
            || !TimeOnly.TryParseExact(
                settings.EndLocalTime,
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out TimeOnly endTime))
        {
            return;
        }

        DateTime utcNow = clock.UtcNow;
        DateTime localNow = timeZone.ToLocal(utcNow);
        if (!VisitorGpsReminderPolicy.ShouldEvaluate(
            localNow,
            startTime,
            endTime,
            settings.ReminderIntervalMinutes))
        {
            return;
        }

        var localDay = DateOnly.FromDateTime(localNow);
        Result<GenerateDailyVisitsResponse> plan = await sender.Send(
            new GenerateDailyVisitsCommand(localDay, 1),
            context.CancellationToken);
        if (plan.IsFailure)
        {
            logger.LogWarning(
                "FieldSales GPS reminder could not materialize visits for {VisitDate}: {ErrorCode}",
                localDay,
                plan.Error.Code);
            return;
        }

        DateTime staleBeforeUtc = utcNow.AddMinutes(-Math.Max(1, settings.LocationStaleAfterMinutes));
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(context.CancellationToken);
        Guid[] userIds =
        [
            .. await connection.QueryAsync<Guid>(new CommandDefinition(
                """
                SELECT DISTINCT profile.UserId
                FROM [fieldsales].RouteVisits AS visit
                INNER JOIN [fieldsales].VisitorProfiles AS profile ON profile.Id = visit.VisitorId
                WHERE visit.VisitDate = @VisitDate
                  AND visit.Status NOT IN (N'done', N'skipped')
                  AND profile.IsActive = 1
                  AND NOT EXISTS (
                      SELECT 1
                      FROM [fieldsales].VisitorLocations AS location
                      WHERE location.VisitorId = visit.VisitorId
                        AND location.ReceivedAtUtc >= @StaleBeforeUtc
                  );
                """,
                new
                {
                    VisitDate = localDay.ToDateTime(TimeOnly.MinValue),
                    StaleBeforeUtc = staleBeforeUtc
                }, cancellationToken: context.CancellationToken))
        ];
        if (userIds.Length == 0)
        {
            return;
        }

        string slot = $"{localNow:yyyyMMdd-HHmm}";
        Result result = await notifier.SendAsync(
            new VisitorGpsReminderNotification(
                userIds,
                settings.Title,
                settings.Body,
                settings.ClickPath,
                $"fieldsales-gps:{slot}",
                $"fieldsales-gps-reminder:{slot}"),
            context.CancellationToken);
        if (result.IsFailure)
        {
            logger.LogWarning(
                "FieldSales GPS reminder could not be queued for {VisitorCount} visitors: {ErrorCode}",
                userIds.Length,
                result.Error.Code);
        }
    }
}
