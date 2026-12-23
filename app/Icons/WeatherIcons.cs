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

using System.Windows.Media;
using System.Windows.Media.Imaging;
using LibreccioWeather.Core.Models;

namespace LibreccioWeather.Icons;

/// <summary>
/// A part of a weather icon that moves by itself.
/// </summary>
internal sealed record WeatherIconLayer(ImageSource Image, WeatherIconAnimator Animator);

public static class WeatherIcons
{
    private const string PathStart = "pack://application:,,,/assets/weather/weather_";
    private const string PathEnd = ".png";

    // One decoded image per icon for the whole app: screens are rebuilt often, and each icon is a 256-pixel PNG.
    private static readonly Dictionary<string, ImageSource> Images = [];
    private static readonly object ImagesGate = new();

    /// <summary>
    /// The image of an icon path from <see cref="GetPath"/>, decoded once and shared.
    /// </summary>
    public static ImageSource? GetImage(string? path)
    {
        if (path is null)
        {
            return null;
        }

        lock (ImagesGate)
        {
            if (!Images.TryGetValue(path, out ImageSource? image))
            {
                var bitmap = new BitmapImage(new Uri(path));
                bitmap.Freeze();
                image = bitmap;
                Images[path] = image;
            }

            return image;
        }
    }

    public static string? GetPath(WeatherCode? code, bool daylight)
    {
        string? name = code switch
        {
            WeatherCode.Clear => daylight ? "clear_day" : "clear_night",
            WeatherCode.PartlyCloudy => daylight ? "partly_cloudy_day" : "partly_cloudy_night",
            WeatherCode.Cloudy => "cloudy",
            WeatherCode.Rain => "rain",
            WeatherCode.Snow => "snow",
            WeatherCode.Wind => "wind",
            WeatherCode.Fog => "fog",
            WeatherCode.Haze => "haze",
            WeatherCode.Sleet => "sleet",
            WeatherCode.Hail => "hail",
            WeatherCode.Thunder => "thunder",
            WeatherCode.Thunderstorm => "thunderstorm",
            _ => null,
        };
        return name is null ? null : PathStart + name + PathEnd;
    }

    /// <summary>
    /// The layers of an icon path from <see cref="GetPath"/>, the top one first.
    /// </summary>
    internal static IReadOnlyList<WeatherIconLayer> GetLayers(string path)
    {
        string name = path[PathStart.Length..^PathEnd.Length];
        int count = name switch
        {
            "clear_night" or "wind" => 1,
            "clear_day" or "cloudy" or "partly_cloudy_night" or "thunder" => 2,
            _ => 3,
        };

        // These icons are animated whole; fog moves three copies of itself.
        bool isWhole = name is "clear_night" or "wind" or "fog";
        return [.. Enumerable.Range(1, count).Select(index => new WeatherIconLayer(
            GetImage(isWhole ? path : $"{PathStart}{name}_{index}{PathEnd}")!, WeatherIconAnimator.Get($"{name}_{index}")))];
    }
}
