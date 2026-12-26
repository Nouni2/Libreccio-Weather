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

using System.Diagnostics;
using System.Globalization;
using System.IO;
using LibreccioWeather.Core.Background;
using LibreccioWeather.Core.Localization;
using LibreccioWeather.Core.Locations;
using LibreccioWeather.Core.Models;
using LibreccioWeather.Core.Notifications;
using LibreccioWeather.Core.Settings;
using LibreccioWeather.Core.Settings.Options;
using LibreccioWeather.Core.Sources;
using LibreccioWeather.Core.Updates;
using LibreccioWeather.Icons;

namespace LibreccioWeather.Notifications;

/// <summary>
/// The app's notifications: weather alerts, precipitation in the next hour, today's and tomorrow's forecasts, failed
/// background updates, and new releases of the app.
/// </summary>
public sealed class WeatherNotifications(
    WindowsNotifications windows, SettingsManager settings, SourceManager sources, string regionCode)
{
    private const string AlertGroup = "alert";
    private const string PrecipitationGroup = "precipitation";
    private const string ForecastGroup = "forecast";
    private const string AppUpdateGroup = "app_update";
    private const string UpdateErrorGroup = "update_error";

    // Each alert takes the next number, so a new one never replaces another still shown.
    private const int AlertIdMinimum = 1000;
    private const int AlertIdMaximum = 1999;
    private const string AlertIdKey = "NOTIFICATION_ID";

    private readonly ConfigStore _config =
        new(Path.Combine(Path.GetDirectoryName(SettingsManager.DefaultPath)!, "notification_preferences.json"));

    // The alerts sent since the app started. A background update and the main screen's refresh can run at the same time and
    // both find the same alert new.
    private readonly HashSet<(string LocationId, string AlertId)> _sentAlerts = [];
    private readonly Lock _sentAlertsLock = new();

    /// <summary>
    /// Whether any weather notification can come: one is on, with the background updates it needs, and Windows allows it.
    /// </summary>
    public bool AreEnabled =>
        (settings.IsTodayForecastEnabled
            || settings.IsTomorrowForecastEnabled
            || ((settings.IsAlertPushEnabled || settings.IsPrecipitationPushEnabled)
                && settings.UpdateInterval != UpdateInterval.Never))
        && windows.IsAllowed;

    /// <summary>
    /// Notifies what an update brought for the first location. A failure is only logged, so it never fails the update.
    /// </summary>
    public void NotifyUpdate(FirstLocationUpdate update)
    {
        try
        {
            CheckAndSendAlert(update.Location, update.OldWeather);
            CheckAndSendPrecipitation(update.Location);
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("The update could not be notified: {0}", exception);
        }
    }

    /// <summary>
    /// Notifies the new alerts that the main screen's own refresh brought for the first location. The refresh saves them, so
    /// the next background update no longer finds them new. The setting needs background updates, so this does too.
    /// </summary>
    public void NotifyRefresh(Location location, Weather oldWeather)
    {
        if (settings.UpdateInterval == UpdateInterval.Never)
        {
            return;
        }

        try
        {
            CheckAndSendAlert(location, oldWeather);
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("The refresh could not be notified: {0}", exception);
        }
    }

    /// <summary>
    /// Says how many locations an update failed for. A click opens the list of errors.
    /// </summary>
    /// <param name="isSilent">Whether it goes straight to the notification center: updates are tried again on their own, so a
    /// failure does not interrupt.</param>
    public void NotifyFailures(IReadOnlyList<UpdateFailure> failures, bool isSilent = true)
    {
        try
        {
            List<IGrouping<string, UpdateFailure>> failuresByLocation =
                [.. failures.GroupBy(failure => failure.Location.FormattedId, StringComparer.Ordinal)];
            UpdateErrorFile.Write(failuresByLocation, sources);

            int count = failuresByLocation.Count;
            NotificationMessage message = new(
                Strings.GetPlural("notification_update_error", count, count), Strings.Get("action_show_errors"), SubText: null);
            windows.Show(
                UpdateErrorGroup,
                UpdateErrorGroup,
                ToastPayload.Create(
                    WithEmoji(NotificationEmojis.UpdateError, message),
                    new NotificationArguments(Action: NotificationAction.ShowUpdateErrors)),
                isSilent: isSilent);
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("The failed update could not be notified: {0}", exception);
        }
    }

    /// <summary>
    /// Shows today's or tomorrow's forecast of a location, or removes the notification when it has none.
    /// </summary>
    public void ShowForecast(Location location, bool today)
    {
        if (ForecastNotifications.Create(
            location, today, settings.GetTemperatureUnit(regionCode), DateTimeOffset.UtcNow,
            settings.AreNotificationEmojisEnabled) is not { } forecast)
        {
            DismissForecast(today);
            return;
        }

        string? icon = NotificationImages.GetWeatherIcon(WeatherIcons.GetPath(forecast.WeatherCode, forecast.IsDaytime));

        // Removed first, so the new one comes up again instead of quietly replacing yesterday's.
        DismissForecast(today);
        windows.Show(ForecastGroup, ForecastTag(today), ToastPayload.Create(forecast.Message, new NotificationArguments(), icon));
    }

    public void DismissForecast(bool today)
    {
        windows.Remove(ForecastGroup, ForecastTag(today));
    }

    /// <summary>
    /// Announces a new release, whose page opens from the notification. Returns false when Windows does not show it.
    /// </summary>
    public bool ShowAppUpdate(Release release)
    {
        // Windows opens the link by itself, so nothing but a web page is handed to it.
        if (!release.ReleaseLink.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || !windows.IsAllowed)
        {
            return false;
        }

        NotificationMessage message = new(Strings.Get("notification_app_update_available"), release.Version, SubText: null);
        return windows.Show(
            AppUpdateGroup,
            AppUpdateGroup,
            ToastPayload.CreateLink(
                WithEmoji(NotificationEmojis.AppUpdate, message),
                release.ReleaseLink,
                Strings.Get("action_download"),
                Strings.Get("notification_do_not_show_again"),
                new NotificationArguments(Action: NotificationAction.StopAppUpdates)));
    }

    private void CheckAndSendAlert(Location location, Weather? oldResult)
    {
        if (location.Weather is not { } weather || !settings.IsAlertPushEnabled)
        {
            return;
        }

        lock (_sentAlertsLock)
        {
            // An alert that has ended counts as new if it comes back.
            _sentAlerts.RemoveWhere(sent => sent.LocationId == location.FormattedId
                && weather.AlertList.All(alert => alert.AlertId != sent.AlertId));
        }

        foreach (Alert alert in AlertNotifications.GetNewAlerts(weather, oldResult))
        {
            bool isNew;
            lock (_sentAlertsLock)
            {
                isNew = _sentAlerts.Add((location.FormattedId, alert.AlertId));
            }

            if (isNew)
            {
                SendAlert(location, alert);
            }
        }
    }

    private void CheckAndSendPrecipitation(Location location)
    {
        if (settings.IsPrecipitationPushEnabled)
        {
            SendPrecipitation(location);
        }
        else
        {
            windows.Remove(PrecipitationGroup, PrecipitationGroup);
        }
    }

    /// <summary>
    /// Shows an alert, whatever the settings.
    /// </summary>
    public void SendAlert(Location location, Alert alert)
    {
        NotificationArguments arguments = new(location.FormattedId, NotificationAction.ShowAlerts, alert.AlertId);
        windows.Show(
            AlertGroup,
            NextAlertId().ToString(CultureInfo.InvariantCulture),
            ToastPayload.Create(WithEmoji(NotificationEmojis.Alert, AlertNotifications.GetMessage(alert)), arguments),
            isHighPriority: true);
    }

    /// <summary>
    /// Shows the precipitation of the next hour, whatever the settings, or removes the notification when there is none.
    /// </summary>
    public void SendPrecipitation(Location location)
    {
        windows.Remove(PrecipitationGroup, PrecipitationGroup);
        if (location.Weather is not { } weather || !MinutelyFormatting.HasMinutelyPrecipitation(weather))
        {
            return;
        }

        NotificationMessage message = new(
            MinutelyFormatting.GetMinutelyTitle(weather),
            MinutelyFormatting.GetMinutelyDescription(weather, location),
            location.GetPlace());
        windows.Show(
            PrecipitationGroup,
            PrecipitationGroup,
            ToastPayload.Create(
                WithEmoji(NotificationEmojis.Precipitation, message), new NotificationArguments(location.FormattedId)),
            isHighPriority: true,
            expiresAt: weather.MinutelyForecast[^1].EndingDate);
    }

    private NotificationMessage WithEmoji(string emoji, NotificationMessage message)
    {
        return settings.AreNotificationEmojisEnabled ? message with { Title = emoji + " " + message.Title } : message;
    }

    private int NextAlertId()
    {
        int id = _config.GetInt(AlertIdKey, AlertIdMinimum) + 1;
        if (id > AlertIdMaximum)
        {
            id = AlertIdMinimum;
        }

        _config.PutInt(AlertIdKey, id);
        return id;
    }

    private static string ForecastTag(bool today)
    {
        return today ? "today" : "tomorrow";
    }
}
