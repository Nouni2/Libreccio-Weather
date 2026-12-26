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
using LibreccioWeather.Core.Localization;
using LibreccioWeather.Core.Locations;
using LibreccioWeather.Core.Models;
using LibreccioWeather.Core.Units;

namespace LibreccioWeather.Core.Notifications;

/// <summary>
/// A forecast notification: what it says, and the weather whose icon it shows.
/// </summary>
public sealed record ForecastNotification(NotificationMessage Message, WeatherCode? WeatherCode, bool IsDaytime);

/// <summary>
/// The notifications of today's and tomorrow's forecasts, and when they are due.
/// </summary>
public static class ForecastNotifications
{
    private const int MinutesPerDay = 24 * 60;

    /// <summary>
    /// The forecast's notification, or null when the weather has no such day. Today's icon is the night's once the Sun
    /// has set; tomorrow's is always the day's.
    /// </summary>
    /// <param name="withEmojis">Whether the day and the night each start with their weather's emoji.</param>
    public static ForecastNotification? Create(
        Location location, bool today, TemperatureUnit temperatureUnit, DateTimeOffset now, bool withEmojis = false)
    {
        if (location.Weather is not { } weather || (today ? weather.Today : weather.Tomorrow) is not { } daily)
        {
            return null;
        }

        string? day = GetHalfDayText("daytime", daily.Day, temperatureUnit);
        string? night = GetHalfDayText("nighttime", daily.Night, temperatureUnit);
        if ((day ?? night) is not { } title)
        {
            return null;
        }

        if (withEmojis)
        {
            string? dayEmoji = NotificationEmojis.GetWeather(daily.Day?.WeatherCode, isDaytime: true);
            string? nightEmoji = NotificationEmojis.GetWeather(daily.Night?.WeatherCode, isDaytime: false);
            title = StartWith(day is null ? nightEmoji : dayEmoji, title);
            night = night is null ? null : StartWith(nightEmoji, night);
        }

        bool isDaytime = !today || RiseProgress.IsDaylight(location, now);
        return new ForecastNotification(
            new NotificationMessage(
                title,
                day is null ? null : night,
                Strings.Get(today ? "daily_today_short" : "daily_tomorrow_short")),
            isDaytime ? daily.Day?.WeatherCode : daily.Night?.WeatherCode,
            isDaytime);
    }

    /// <summary>
    /// Minutes until the next notification at a time of day, on the clock of <paramref name="now"/>. A time already
    /// reached is for tomorrow. After a notification, <paramref name="nextDay"/> always adds a day, so one that came a
    /// few seconds early is not sent twice.
    /// </summary>
    public static int GetDelayInMinutes(TimeOnly time, bool nextDay, DateTime now)
    {
        int delay = ((time.Hour - now.Hour) * 60) + (time.Minute - now.Minute);
        if (delay <= 0 || nextDay)
        {
            delay += MinutesPerDay;
        }

        return delay;
    }

    /// <summary>
    /// A time of day stored as "HH:mm", or the default one when the stored text is not a time.
    /// </summary>
    public static TimeOnly ParseTime(string time, string defaultTime)
    {
        return TimeOnly.TryParseExact(time, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly parsed)
            ? parsed
            : TimeOnly.ParseExact(defaultTime, "H:mm", CultureInfo.InvariantCulture);
    }

    private static string StartWith(string? emoji, string text)
    {
        return emoji is null ? text : emoji + " " + text;
    }

    // Such as "Daytime: 21° • Clear sky", with only the parts the forecast has.
    private static string? GetHalfDayText(string labelKey, HalfDay? halfDay, TemperatureUnit temperatureUnit)
    {
        string? temperature = halfDay?.Temperature?.Value is { } value
            ? UnitFormatting.Format(value, temperatureUnit, UnitWidth.Narrow)
            : null;
        string text = string.Join(
            Strings.Get("dot_separator"),
            new[] { temperature, halfDay?.WeatherText }.Where(part => !string.IsNullOrEmpty(part)));
        return text.Length == 0 ? null : Strings.Get(labelKey) + Strings.Get("colon_separator") + text;
    }
}
