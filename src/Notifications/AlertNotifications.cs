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

using LibreccioWeather.Core.Localization;
using LibreccioWeather.Core.Models;

namespace LibreccioWeather.Core.Notifications;

/// <summary>
/// Which alerts a refresh notifies, and what each notification says.
/// </summary>
public static class AlertNotifications
{
    /// <summary>
    /// The alerts that were not in the previous weather, by identity and by headline, without the minor ones. Without
    /// previous weather, every alert is new, the minor ones included.
    /// </summary>
    public static IReadOnlyList<Alert> GetNewAlerts(Weather weather, Weather? oldResult)
    {
        if (oldResult is null)
        {
            return weather.AlertList;
        }

        HashSet<string> ids = new(StringComparer.Ordinal);
        HashSet<string> headlines = new(StringComparer.Ordinal);
        foreach (Alert alert in oldResult.AlertList.Where(alert => alert.Severity != AlertSeverity.Minor))
        {
            ids.Add(alert.AlertId);
            headlines.Add(GetHeadline(alert));
        }

        return [.. weather.AlertList.Where(alert => alert.Severity != AlertSeverity.Minor
            && !ids.Contains(alert.AlertId)
            && !headlines.Contains(GetHeadline(alert)))];
    }

    public static NotificationMessage GetMessage(Alert alert)
    {
        // The start is given in the computer's time zone, not the location's.
        string? time = alert.StartDate is { } startDate
            ? DateFormatting.GetFormattedLongDateTime(startDate, TimeZoneInfo.Local)
            : null;
        string? description = alert.Description is null ? null : AlertFormatting.GetPlainDescription(alert.Description);
        return new NotificationMessage(GetHeadline(alert), description, time);
    }

    private static string GetHeadline(Alert alert)
    {
        return string.IsNullOrEmpty(alert.Headline) ? Strings.Get("alert") : alert.Headline;
    }
}
