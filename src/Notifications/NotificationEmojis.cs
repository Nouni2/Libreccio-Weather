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

using LibreccioWeather.Core.Models;

namespace LibreccioWeather.Core.Notifications;

/// <summary>
/// The emojis that can start a notification's lines.
/// </summary>
public static class NotificationEmojis
{
    public const string Alert = "⚠️";

    public const string Precipitation = "🌧️";

    public const string AppUpdate = "⬇️";

    public const string UpdateError = "❌";

    /// <summary>
    /// The emoji closest to a weather condition, or null for an unknown one.
    /// </summary>
    public static string? GetWeather(WeatherCode? code, bool isDaytime)
    {
        return code switch
        {
            WeatherCode.Clear => isDaytime ? "☀️" : "🌙",
            WeatherCode.PartlyCloudy => isDaytime ? "⛅" : "☁️",
            WeatherCode.Cloudy => "☁️",
            WeatherCode.Rain => "🌧️",
            WeatherCode.Snow or WeatherCode.Sleet or WeatherCode.Hail => "🌨️",
            WeatherCode.Wind => "💨",
            WeatherCode.Fog or WeatherCode.Haze => "🌫️",
            WeatherCode.Thunder => "🌩️",
            WeatherCode.Thunderstorm => "⛈️",
            _ => null,
        };
    }
}
