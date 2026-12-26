/*
 * This file is part of Libreccio Weather.
 *
 * Libreccio Weather is free software: you can redistribute it and/or modify it
 * under the terms of the GNU General Public License as published by the Free
 * Software Foundation, version 3 of the License.
 *
 * Libreccio Weather is distributed in the hope that it will be useful, but
 * WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY
 * or FITNESS FOR A PARTICULAR PURPOSE. See the GNU General Public License for
 * more details.
 *
 * You should have received a copy of the GNU General Public License along
 * with Libreccio Weather. If not, see <https://www.gnu.org/licenses/>.
 */

using System.Globalization;

namespace LibreccioWeather.Core.Localization;

public static class DateFormatting
{
    public static string GetFormattedFullDayAndMonth(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        return Capitalize(FormatInChosenOrder(date, timeZone, "MMMMd") ?? FormatBestPattern(date, timeZone, "MMMMd", "M"));
    }

    /// <summary>
    /// The day and abbreviated month, such as "12 Nov", starting with a capital.
    /// </summary>
    public static string GetFormattedMediumDayAndMonth(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        return Capitalize(FormatInChosenOrder(date, timeZone, "dMMM") ?? FormatBestPattern(date, timeZone, "dMMM", "d MMM"));
    }

    public static string GetWeek(DateTimeOffset date, TimeZoneInfo timeZone, bool full = false)
    {
        return Capitalize(TimeZoneInfo.ConvertTime(date, timeZone).ToString(full ? "dddd" : "ddd", Strings.Culture));
    }

    /// <summary>
    /// Whether Windows shows times on a 12-hour clock.
    /// </summary>
    public static bool Is12Hour => !CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('H');

    public static string GetHour(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        bool twelveHour = Is12Hour;
        if (twelveHour && Icu.SupportsRelativeTimes
            && Icu.FormatDate(date, "ah", timeZone, Strings.Culture) is { } formatted)
        {
            return formatted;
        }

        return TimeZoneInfo.ConvertTime(date, timeZone).ToString(twelveHour ? "h tt" : "H:mm", Strings.Culture);
    }

    public static string GetFormattedTime(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        bool twelveHour = Is12Hour;
        if (twelveHour && Icu.SupportsRelativeTimes
            && Icu.FormatDate(date, "ahmm", timeZone, Strings.Culture) is { } formatted)
        {
            return formatted;
        }

        return TimeZoneInfo.ConvertTime(date, timeZone).ToString(twelveHour ? "h:mm tt" : "HH:mm", Strings.Culture);
    }

    /// <summary>
    /// The full date and the time to the second, such as "November 12, 2026 14:00:00".
    /// </summary>
    public static string GetFormattedLongDateTime(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        string day = FormatInChosenOrder(date, timeZone, "yMMMMd") ?? FormatBestPattern(date, timeZone, "yMMMMd", "d MMMM yyyy");
        string time = Is12Hour
            ? FormatBestPattern(date, timeZone, "ahmmss", "h:mm:ss tt")
            : TimeZoneInfo.ConvertTime(date, timeZone).ToString("HH:mm:ss", Strings.Culture);
        return day + " " + time;
    }

    /// <summary>
    /// One field of a clock in a pattern such as "HH", "hh" or "mm", zero-padded. Android pads it with String.format in
    /// the default locale; ICU formats the exact pattern in the selected language, and without ICU, .NET writes Latin
    /// digits.
    /// </summary>
    public static string FormatClockField(DateTimeOffset date, TimeZoneInfo timeZone, string pattern)
    {
        if (Icu.SupportsRelativeTimes
            && Icu.FormatDate(date, pattern, pattern, timeZone, Icu.GetLocaleId(Strings.Culture)) is { } formatted)
        {
            return formatted;
        }

        return TimeZoneInfo.ConvertTime(date, timeZone).ToString(pattern, Strings.Culture);
    }

    /// <summary>
    /// The numeric date with its year, in a chosen format or in the selected language's own.
    /// </summary>
    public static string GetFormattedNumericDate(DateTimeOffset date, TimeZoneInfo timeZone, DateFormat? format)
    {
        return format is null
            ? FormatBestPattern(date, timeZone, "yMMdd", "d")
            : FormatPattern(date, timeZone, format.Pattern, format.Pattern);
    }

    public static string GetFormattedShortDayAndMonth(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        if (FormatterSettings.DateFormat is { } format)
        {
            return FormatPattern(date, timeZone, format.ShortPattern, format.ShortPattern);
        }

        if (Icu.SupportsRelativeTimes
            && Icu.FormatDate(date, "MMdd", timeZone, Strings.Culture) is { } formatted)
        {
            return formatted;
        }

        return TimeZoneInfo.ConvertTime(date, timeZone).ToString("MM-dd", Strings.Culture);
    }

    public static string GetFormattedDayOfTheMonth(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        return FormatBestPattern(date, timeZone, "dd", "dd");
    }

    /// <summary>
    /// The abbreviated month, such as "Oct".
    /// </summary>
    public static string GetFormattedAbbreviatedMonth(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        return FormatBestPattern(date, timeZone, "MMM", "MMM");
    }

    /// <summary>
    /// "Today", "Yesterday" or "Tomorrow", the weekday within a week, then the weekday with its date, such as
    /// "Monday 3 November".
    /// </summary>
    public static string GetFullLabel(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (date > now.AddDays(6))
        {
            return Capitalize(FormatInChosenOrder(date, timeZone, "EEEEdMMMM")
                ?? FormatBestPattern(date, timeZone, "EEEEdMMMM", "dddd d MMMM"));
        }

        DateTime current = TimeZoneInfo.ConvertTime(now, timeZone).DateTime;
        DateTime thisDay = TimeZoneInfo.ConvertTime(date, timeZone).DateTime;
        if (current.Year == thisDay.Year && current.DayOfYear == thisDay.DayOfYear)
        {
            return Strings.Get("daily_today");
        }

        if ((current.Year == thisDay.Year && current.DayOfYear - 1 == thisDay.DayOfYear)
            || (current.Year - 1 == thisDay.Year && current.DayOfYear == 1 && thisDay.DayOfYear is >= 365 and <= 366))
        {
            return Strings.Get("daily_yesterday");
        }

        if ((current.Year == thisDay.Year && current.DayOfYear + 1 == thisDay.DayOfYear)
            || (current.Year + 1 == thisDay.Year && thisDay.DayOfYear == 1 && current.DayOfYear is >= 365 and <= 366))
        {
            return Strings.Get("daily_tomorrow");
        }

        return GetWeek(date, timeZone, full: true);
    }

    /// <summary>
    /// A date with its month's name, day and month in the order of the chosen date format. Null when no format is
    /// chosen or when the language's own pattern already has that order, which also keeps its words and punctuation.
    /// </summary>
    internal static string? FormatInChosenOrder(DateTimeOffset date, TimeZoneInfo timeZone, string skeleton)
    {
        if (FormatterSettings.DateFormat is not { } format)
        {
            return null;
        }

        string ownPattern = (Icu.SupportsRelativeTimes ? Icu.GetBestPattern(skeleton, Strings.Culture) : null)
            ?? Strings.Culture.DateTimeFormat.MonthDayPattern;
        if (DateFormat.PutsMonthFirst(ownPattern) == format.IsMonthFirst)
        {
            return null;
        }

        (string dayFirst, string monthFirst) = skeleton switch
        {
            "dMMM" => ("d MMM", "MMM d"),
            "MMMMd" => ("d MMMM", "MMMM d"),
            "EEEEdMMMM" => ("EEEE d MMMM", "EEEE, MMMM d"),
            "yMMMMd" => ("d MMMM yyyy", "MMMM d, yyyy"),
            _ => throw new ArgumentOutOfRangeException(nameof(skeleton), skeleton, null),
        };
        string pattern = format.IsMonthFirst ? monthFirst : dayFirst;
        return FormatPattern(date, timeZone, pattern, pattern.Replace("EEEE", "dddd", StringComparison.Ordinal));
    }

    private static string FormatPattern(DateTimeOffset date, TimeZoneInfo timeZone, string pattern, string fallbackPattern)
    {
        if (Icu.SupportsRelativeTimes
            && Icu.FormatDate(date, pattern, pattern, timeZone, Icu.GetLocaleId(Strings.Culture)) is { } formatted)
        {
            return formatted;
        }

        return TimeZoneInfo.ConvertTime(date, timeZone).ToString(fallbackPattern, Strings.Culture);
    }

    // The ICU best pattern for a skeleton in the selected language, or the closest .NET pattern without ICU.
    private static string FormatBestPattern(DateTimeOffset date, TimeZoneInfo timeZone, string skeleton, string fallbackPattern)
    {
        if (Icu.SupportsRelativeTimes && Icu.FormatDate(date, skeleton, timeZone, Strings.Culture) is { } formatted)
        {
            return formatted;
        }

        return TimeZoneInfo.ConvertTime(date, timeZone).ToString(fallbackPattern, Strings.Culture);
    }

    private static string Capitalize(string value)
    {
        return value.Length > 0 && char.IsLower(value[0])
            ? value[..1].ToUpper(Strings.Culture) + value[1..] : value;
    }
}

