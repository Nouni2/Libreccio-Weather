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
using LibreccioWeather.Core.Database;
using LibreccioWeather.Core.Notifications;
using LibreccioWeather.Core.Settings;
using LibreccioWeather.Notifications;
using Microsoft.Win32;

namespace LibreccioWeather.Background;

/// <summary>
/// Sends the notification of today's or of tomorrow's forecast each day at the time chosen in the settings. One that
/// fell due while the app was closed or the computer was asleep is sent as soon as it can.
/// </summary>
public sealed class ForecastNotificationScheduler : IDisposable
{
    // The longest wait of the timer. Checked again after it, a wait survives a change of the computer's clock.
    private const long MaximumWait = 60 * 60 * 1000;

    // Later than this, a notification missed its time rather than waited for the timer.
    private static readonly TimeSpan OnTimeLimit = TimeSpan.FromMinutes(5);

    private readonly bool _today;
    private readonly SettingsManager _settings;
    private readonly LocationRepository _locations;
    private readonly WeatherRepository _weather;
    private readonly WeatherNotifications _notifications;
    private readonly Timer _timer;
    private readonly Lock _lock = new();
    private bool _isRunning;
    private bool _disposed;

    /// <param name="today">True for today's forecast, false for tomorrow's.</param>
    public ForecastNotificationScheduler(
        bool today,
        SettingsManager settings,
        LocationRepository locations,
        WeatherRepository weather,
        WeatherNotifications notifications)
    {
        _today = today;
        _settings = settings;
        _locations = locations;
        _weather = weather;
        _notifications = notifications;
        _timer = new Timer(_ => _ = RunAsync(), null, Timeout.Infinite, Timeout.Infinite);
    }

    private bool IsEnabled => _today ? _settings.IsTodayForecastEnabled : _settings.IsTomorrowForecastEnabled;

    public void Start()
    {
        _settings.SettingsChanged += OnSettingsChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        if (IsEnabled && _settings.GetForecastDueTimestamp(_today) > 0)
        {
            Arm();
        }
        else
        {
            SetupTask(nextDay: false);
        }
    }

    public void Dispose()
    {
        _settings.SettingsChanged -= OnSettingsChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        lock (_lock)
        {
            _disposed = true;
            _timer.Dispose();
        }
    }

    // Plans the next notification from the chosen time, or none while the setting is off.
    private void SetupTask(bool nextDay)
    {
        long due = 0;
        if (IsEnabled)
        {
            TimeOnly time = _today
                ? ForecastNotifications.ParseTime(_settings.TodayForecastTime, SettingsManager.DefaultTodayForecastTime)
                : ForecastNotifications.ParseTime(_settings.TomorrowForecastTime, SettingsManager.DefaultTomorrowForecastTime);
            int delay = ForecastNotifications.GetDelayInMinutes(time, nextDay, DateTime.Now);
            due = DateTimeOffset.UtcNow.AddMinutes(delay).ToUnixTimeMilliseconds();
        }

        if (due != _settings.GetForecastDueTimestamp(_today))
        {
            _settings.SetForecastDueTimestamp(_today, due);
        }

        Arm();
    }

    private void Arm()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            long due = _settings.GetForecastDueTimestamp(_today);
            long delay = due == 0
                ? Timeout.Infinite
                : Math.Clamp(due - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), 0, MaximumWait);
            _timer.Change(delay, Timeout.Infinite);
        }
    }

    private async Task RunAsync()
    {
        bool isOnTime;
        lock (_lock)
        {
            long due = _settings.GetForecastDueTimestamp(_today);
            if (_disposed || _isRunning || due == 0)
            {
                return;
            }

            if (due > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
            {
                Arm();
                return;
            }

            isOnTime = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds(due) < OnTimeLimit;
            _isRunning = true;
        }

        try
        {
            if (IsEnabled && await _locations.GetFirstLocationAsync(withParameters: false).ConfigureAwait(false) is { } location)
            {
                Core.Models.Weather? weather = await _weather.GetWeatherByLocationIdAsync(location.FormattedId).ConfigureAwait(false);
                _notifications.ShowForecast(location with { Weather = weather }, _today);
            }
            else
            {
                _notifications.DismissForecast(_today);
            }
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("The forecast could not be notified: {0}", exception);
        }
        finally
        {
            lock (_lock)
            {
                _isRunning = false;
            }

            // One missed the evening before and sent in the morning must not skip the evening to come.
            SetupTask(nextDay: isOnTime);
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        string? name = (e as SettingsChangedEventArgs)?.PropertyName;
        bool isOwnSetting = _today
            ? name is nameof(SettingsManager.IsTodayForecastEnabled) or nameof(SettingsManager.TodayForecastTime)
            : name is nameof(SettingsManager.IsTomorrowForecastEnabled) or nameof(SettingsManager.TomorrowForecastTime);
        if (isOwnSetting)
        {
            SetupTask(nextDay: false);
        }
    }

    // The timer does not count the time spent asleep.
    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Arm();
        }
    }
}
