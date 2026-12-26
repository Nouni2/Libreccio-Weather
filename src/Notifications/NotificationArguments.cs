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

namespace LibreccioWeather.Core.Notifications;

public enum NotificationAction
{
    /// <summary>
    /// Shows the location, or the first one without an identifier.
    /// </summary>
    ShowLocation,

    /// <summary>
    /// Shows the location's alerts, from the one given.
    /// </summary>
    ShowAlerts,

    /// <summary>
    /// Opens the file listing the errors of the last failed update.
    /// </summary>
    ShowUpdateErrors,

    /// <summary>
    /// Turns the notifications of new releases off.
    /// </summary>
    StopAppUpdates,
}

/// <summary>
/// What a click on a notification or on one of its buttons does. Windows keeps it as text with the notification and
/// hands it back on the click.
/// </summary>
public sealed record NotificationArguments(
    string? LocationId = null, NotificationAction Action = NotificationAction.ShowLocation, string? AlertId = null)
{
    private const string ActionKey = "action";
    private const string LocationKey = "location";
    private const string AlertKey = "alert";

    public static NotificationArguments Parse(string text)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach (string pair in text.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int separator = pair.IndexOf('=');
            if (separator > 0)
            {
                values[pair[..separator]] = Uri.UnescapeDataString(pair[(separator + 1)..]);
            }
        }

        // An unknown action, such as one from another version of the app, only opens the app.
        _ = Enum.TryParse(values.GetValueOrDefault(ActionKey), out NotificationAction action);
        return new NotificationArguments(values.GetValueOrDefault(LocationKey), action, values.GetValueOrDefault(AlertKey));
    }

    /// <summary>
    /// The arguments as text. Values are escaped, because a location's identifier contains the separator itself.
    /// </summary>
    public string ToText()
    {
        List<string> pairs = [ActionKey + "=" + Action];
        if (LocationId is not null)
        {
            pairs.Add(LocationKey + "=" + Uri.EscapeDataString(LocationId));
        }

        if (AlertId is not null)
        {
            pairs.Add(AlertKey + "=" + Uri.EscapeDataString(AlertId));
        }

        return string.Join('&', pairs);
    }
}
