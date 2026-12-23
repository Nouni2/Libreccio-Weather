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
using System.Windows;
using System.Xml.Linq;

namespace LibreccioWeather.Icons;

/// <summary>
/// Where a layer of a weather icon is at a moment of its animation.
/// </summary>
internal readonly record struct WeatherIconPose(
    double TranslationX, double TranslationY, double Rotation, double ScaleX, double ScaleY, double Alpha);

/// <summary>
/// The animation of one layer of a weather icon, read from an Android animator file: sets of property animations that
/// run together or one after the other.
/// </summary>
internal sealed class WeatherIconAnimator
{
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";
    private static readonly Dictionary<string, WeatherIconAnimator> Loaded = [];

    private readonly List<Step> _steps = [];

    private WeatherIconAnimator(XElement root)
    {
        Duration = Read(root, 0);
    }

    /// <summary>
    /// In milliseconds.
    /// </summary>
    public double Duration { get; }

    /// <summary>
    /// The animator of a file in assets/weather/animators, such as "rain_2", read once and shared.
    /// </summary>
    public static WeatherIconAnimator Get(string name)
    {
        if (!Loaded.TryGetValue(name, out WeatherIconAnimator? animator))
        {
            var uri = new Uri($"pack://application:,,,/assets/weather/animators/weather_{name}.xml");
            using System.IO.Stream stream = Application.GetResourceStream(uri).Stream;
            animator = new WeatherIconAnimator(XDocument.Load(stream).Root!);
            Loaded[name] = animator;
        }

        return animator;
    }

    /// <summary>
    /// The layer's pose at a time in milliseconds. Each property takes the value of the last animation to have started,
    /// which keeps its end value once it is over, and rests until one starts.
    /// </summary>
    public WeatherIconPose GetPose(double time)
    {
        double Value(string property, double rest)
        {
            Step? current = null;
            foreach (Step step in _steps)
            {
                if (step.Property == property && step.Start <= time && (current is null || step.Start >= current.Start))
                {
                    current = step;
                }
            }

            return current?.GetValue(time) ?? rest;
        }

        return new WeatherIconPose(
            Value("translationX", 0), Value("translationY", 0), Value("rotation", 0),
            Value("scaleX", 1), Value("scaleY", 1), Value("alpha", 1));
    }

    // Adds an element's animations from a start time, and returns when they are over.
    private double Read(XElement element, double start)
    {
        if (element.Name.LocalName == "set")
        {
            bool sequential = (string?)element.Attribute(Android + "ordering") == "sequentially";
            double end = start;
            foreach (XElement child in element.Elements())
            {
                double childEnd = Read(child, sequential ? end : start);
                end = Math.Max(end, childEnd);
            }

            return end;
        }

        double Number(string name, double fallback)
        {
            return element.Attribute(Android + name) is { } attribute
                ? double.Parse(attribute.Value, CultureInfo.InvariantCulture)
                : fallback;
        }

        var step = new Step(
            (string)element.Attribute(Android + "propertyName")!,
            start + Number("startOffset", 0),
            Number("duration", 300),
            Number("valueFrom", 0),
            Number("valueTo", 0),
            (int)Number("repeatCount", 0),
            ((string?)element.Attribute(Android + "interpolator"))?.Split('/')[^1]);
        _steps.Add(step);
        return step.Start + step.Duration * (step.Repeats + 1);
    }

    // Every repeat in these files runs backwards from the run before it.
    private sealed record Step(
        string Property, double Start, double Duration, double From, double To, int Repeats, string? Interpolator)
    {
        public double GetValue(double time)
        {
            double run = Math.Clamp((time - Start) / Duration, 0, Repeats + 1);
            int index = Math.Min((int)run, Repeats);
            double fraction = run - index;
            if (index % 2 == 1)
            {
                fraction = 1 - fraction;
            }

            return From + (To - From) * Interpolate(fraction);
        }

        private double Interpolate(double t)
        {
            switch (Interpolator)
            {
                case "overshoot_interpolator":
                    const double Tension = 2;
                    t -= 1;
                    return t * t * ((Tension + 1) * t + Tension) + 1;
                case "bounce_interpolator":
                    static double Bounce(double x) => x * x * 8;
                    t *= 1.1226;
                    return t < 0.3535 ? Bounce(t)
                        : t < 0.7408 ? Bounce(t - 0.54719) + 0.7
                        : t < 0.9644 ? Bounce(t - 0.8526) + 0.9
                        : Bounce(t - 1.0435) + 0.95;
                default:
                    // An animator without an interpolator speeds up and slows down.
                    return Math.Cos((t + 1) * Math.PI) / 2 + 0.5;
            }
        }
    }
}
