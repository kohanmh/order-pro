using System.Globalization;

namespace OrderPro.BuildingBlocks.Domain.ValueObjects;

public readonly record struct PersianDate : IParsable<PersianDate>
{
    private static readonly PersianCalendar Calendar = new();

    public int Year { get; }
    public int Month { get; }
    public int Day { get; }

    private PersianDate(int year, int month, int day)
    {
        Year = year;
        Month = month;
        Day = day;
    }
    public static PersianDate FromDateTime(DateTime dateTime)
    {
        DateTime dateOnly = dateTime.Date;
        return new PersianDate(
            Calendar.GetYear(dateOnly),
            Calendar.GetMonth(dateOnly),
            Calendar.GetDayOfMonth(dateOnly));
    }

    public static string FromUtcDateTime(DateTime utcDateTime)
    {
        DateTime localDateTime = TimeZoneInfo.ConvertTimeFromUtc(utcDateTime, TimeZoneInfo.Local);
        return string.Create(CultureInfo.InvariantCulture, $"{FromDateTime(localDateTime)} {localDateTime:HH:mm:ss}");
    }

    public static PersianDate From(int year, int month, int day)
    {
        if (!IsValid(year, month, day))
        {
            throw new ArgumentException("تاریخ شمسی وارد شده معتبر نیست.");
        }
        return new PersianDate(year, month, day);
    }
    public DateTime ToDateTime()
    {
        return Calendar.ToDateTime(Year, Month, Day, 0, 0, 0, 0);
    }
    public static bool IsValid(int year, int month, int day)
    {
        if (year < 1 || month < 1 || month > 12 || day < 1)
        {
            return false;
        }
        return day <= Calendar.GetDaysInMonth(year, month);
    }
    public override string ToString() => $"{Year:0000}/{Month:00}/{Day:00}";

    public string ToLongString()
    {
        string[] monthNames =
        [
            "فروردین", "اردیبهشت", "خرداد",
            "تیر", "مرداد", "شهریور",
            "مهر", "آبان", "آذر",
            "دی", "بهمن", "اسفند"
        ];
        return $"{Day} {monthNames[Month - 1]} {Year}";
    }


    public static PersianDate Parse(string s, IFormatProvider? provider)
    {
        if (!TryParse(s, provider, out PersianDate result))
        {
            throw new FormatException($"Cannot parse '{s}' as PersianDate. Expected format: yyyy/MM/dd or yyyy-MM-dd.");
        }

        return result;
    }
    public static bool TryParse(string? s, IFormatProvider? provider, out PersianDate result)
    {
        result = default;

        if (string.IsNullOrWhiteSpace(s))
        {
            return false;
        }

        string[] parts = s.Split(['/', '-'], StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length != 3)
        {
            return false;
        }

        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int year))
        {
            return false;
        }

        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int month))
        {
            return false;
        }

        if (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int day))
        {
            return false;
        }

        if (!IsValid(year, month, day))
        {
            return false;
        }

        result = new PersianDate(year, month, day);
        return true;
    }
}
