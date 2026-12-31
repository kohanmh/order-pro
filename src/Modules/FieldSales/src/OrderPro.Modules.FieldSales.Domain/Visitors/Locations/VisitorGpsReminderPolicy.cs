namespace OrderPro.Modules.FieldSales.Domain.Visitors;

public static class VisitorGpsReminderPolicy
{
    public static bool ShouldEvaluate(
        DateTime localNow,
        TimeOnly startTime,
        TimeOnly endTime,
        int reminderIntervalMinutes)
    {
        if (reminderIntervalMinutes <= 0 || endTime <= startTime)
        {
            return false;
        }

        var current = TimeOnly.FromDateTime(localNow);
        if (current < startTime || current >= endTime)
        {
            return false;
        }

        int elapsedMinutes = (int)(current.ToTimeSpan() - startTime.ToTimeSpan()).TotalMinutes;
        return elapsedMinutes % reminderIntervalMinutes == 0;
    }
}
