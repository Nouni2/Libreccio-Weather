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

using System.Windows;
using System.Windows.Media.Animation;
using LibreccioWeather.Display;

namespace LibreccioWeather.Motion;

/// <summary>
/// A damped spring, as Material 3's motion uses for movement and shape: the lower its damping ratio below 1, the more
/// it swings past its end before it settles.
/// </summary>
internal sealed record Spring(double Damping, double Stiffness)
{
    /// <summary>
    /// Material 3's expressive spring for small components: a slight bounce.
    /// </summary>
    public static Spring FastSpatial { get; } = new(0.6, 800);

    /// <summary>
    /// The squash of a pressed element, which has to keep up with a quick click.
    /// </summary>
    public static Spring Squash { get; } = new(0.7, 1800);

    // A released element wobbles like jelly, as its width and height swing at different speeds.
    public static Spring JellyWidth { get; } = new(0.36, 620);

    public static Spring JellyHeight { get; } = new(0.3, 480);

    /// <summary>
    /// A screen sliding into place, with one soft bounce.
    /// </summary>
    public static Spring Page { get; } = new(0.62, 260);

    // A dialog or a message that pops up wobbles less than a released button, as it holds text to read.
    public static Spring PopWidth { get; } = new(0.55, 520);

    public static Spring PopHeight { get; } = new(0.45, 400);

    /// <summary>
    /// No visible bounce, for a menu, whose popup window would cut off anything past its edges.
    /// </summary>
    public static Spring Menu { get; } = new(0.95, 900);

    // The spring counts as settled within a thousandth of the distance.
    private const double Rest = 0.001;

    /// <summary>
    /// An animation to a value, at the refresh rate of the element's monitor and following Windows' animation effects.
    /// </summary>
    public DoubleAnimation To(double value, DependencyObject element)
    {
        double decay = Damping * Math.Sqrt(Stiffness);
        double seconds = Math.Log(1 / (Rest * Math.Sqrt(1 - Damping * Damping))) / decay;
        var animation = new DoubleAnimation(value, TimeSpan.FromSeconds(seconds))
        {
            EasingFunction = new SpringEase { Damping = Damping, Stiffness = Stiffness, Seconds = seconds },
        };
        RefreshRate.Apply(animation, element);
        AnimationEffects.Apply(animation);
        return animation;
    }

    private sealed class SpringEase : EasingFunctionBase
    {
        public SpringEase()
        {
            EasingMode = EasingMode.EaseIn;
        }

        public double Damping { get; init; }

        public double Stiffness { get; init; }

        public double Seconds { get; init; }

        protected override double EaseInCore(double normalizedTime)
        {
            if (normalizedTime >= 1)
            {
                return 1;
            }

            double time = normalizedTime * Seconds;
            double frequency = Math.Sqrt(Stiffness);
            double decay = Damping * frequency;
            double swing = frequency * Math.Sqrt(1 - Damping * Damping);
            return 1 - Math.Exp(-decay * time) * (Math.Cos(swing * time) + decay / swing * Math.Sin(swing * time));
        }

        protected override Freezable CreateInstanceCore()
        {
            return new SpringEase { Damping = Damping, Stiffness = Stiffness, Seconds = Seconds };
        }
    }
}
