using System.Globalization;
using System.Text.RegularExpressions;

namespace OrderPro.Modules.Identity.Domain.Otps;

public static partial class JalaliBirthDate
{
    /// <summary>
    /// Normalizes a Jalali birth date to <c>yyyy/MM/dd</c> (ASCII digits) for Finnotech identificationInquiry.
    /// </summary>
    public static Result<string> Normalize(string? value, DateTime utcNow)
    {
        string text = IranianMobile.TranslateDigits(value ?? string.Empty).Trim();
        text = text.Replace('-', '/').Replace('.', '/');
        Match match = BirthDatePattern().Match(text);
        if (!match.Success)
        {
            return Result.Failure<string>(OtpErrors.BirthDateInvalid);
        }

        int year = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        int month = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        int day = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        if (month is < 1 or > 12 || day is < 1 or > 31 || year is < 1200 or > 1500)
        {
            return Result.Failure<string>(OtpErrors.BirthDateInvalid);
        }

        var calendar = new PersianCalendar();
        try
        {
            _ = calendar.ToDateTime(year, month, day, 0, 0, 0, 0);
        }
        catch (ArgumentOutOfRangeException)
        {
            return Result.Failure<string>(OtpErrors.BirthDateInvalid);
        }
        catch (ArgumentException)
        {
            return Result.Failure<string>(OtpErrors.BirthDateInvalid);
        }

        int todayYear = calendar.GetYear(utcNow);
        int todayMonth = calendar.GetMonth(utcNow);
        int todayDay = calendar.GetDayOfMonth(utcNow);
        if (year > todayYear
            || (year == todayYear && month > todayMonth)
            || (year == todayYear && month == todayMonth && day > todayDay))
        {
            return Result.Failure<string>(OtpErrors.BirthDateInvalid);
        }

        return string.Format(CultureInfo.InvariantCulture, "{0:D4}/{1:D2}/{2:D2}", year, month, day);
    }

    [GeneratedRegex(@"^(\d{4})/(\d{1,2})/(\d{1,2})$", RegexOptions.CultureInvariant)]
    private static partial Regex BirthDatePattern();
}
