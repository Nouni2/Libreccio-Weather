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
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LibreccioWeather.Display;
using LibreccioWeather.Icons;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace LibreccioWeather.Controls.Details;

/// <summary>
/// A weather icon drawn in layers, which plays its animation when clicked or when the pointer comes over it.
/// </summary>
public sealed class AnimatedWeatherIcon : FrameworkElement
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(string), typeof(AnimatedWeatherIcon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnIconChanged));

    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(AnimatedWeatherIcon),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    // The time since the start in milliseconds, or -1 at rest.
    private static readonly DependencyProperty TimeProperty = DependencyProperty.Register(
        "Time", typeof(double), typeof(AnimatedWeatherIcon),
        new FrameworkPropertyMetadata(-1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    // The animations move layers by physical pixels of a phone, taken as 420 dpi, where a unit is 2.625 pixels.
    private const double PixelsPerUnit = 2.625;

    private IReadOnlyList<WeatherIconLayer> _layers = [];

    public AnimatedWeatherIcon()
    {
        FlowDirection = System.Windows.FlowDirection.LeftToRight;
    }

    /// <summary>
    /// The path of the still icon, from <see cref="WeatherIcons.GetPath"/>.
    /// </summary>
    public string? Icon
    {
        get => (string?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        Play();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        Play();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var bounds = new Rect(RenderSize);
        drawingContext.DrawRectangle(System.Windows.Media.Brushes.Transparent, null, bounds);
        double time = (double)GetValue(TimeProperty);
        if (time < 0 || !IsAnimated)
        {
            drawingContext.DrawImage(WeatherIcons.GetImage(Icon), bounds);
            return;
        }

        // The first layer is on top.
        for (int i = _layers.Count - 1; i >= 0; i--)
        {
            WeatherIconPose pose = _layers[i].Animator.GetPose(time);
            double centerX = bounds.Width / 2;
            double centerY = bounds.Height / 2;
            drawingContext.PushOpacity(Math.Clamp(pose.Alpha, 0, 1));
            drawingContext.PushTransform(new TranslateTransform(pose.TranslationX / PixelsPerUnit, pose.TranslationY / PixelsPerUnit));
            drawingContext.PushTransform(new RotateTransform(pose.Rotation, centerX, centerY));
            drawingContext.PushTransform(new ScaleTransform(pose.ScaleX, pose.ScaleY, centerX, centerY));
            drawingContext.DrawImage(_layers[i].Image, bounds);
            drawingContext.Pop();
            drawingContext.Pop();
            drawingContext.Pop();
            drawingContext.Pop();
        }
    }

    private static void OnIconChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var icon = (AnimatedWeatherIcon)sender;
        icon.BeginAnimation(TimeProperty, null);
        icon._layers = [];
    }

    private void Play()
    {
        if (!IsAnimated || Icon is null || !AnimationEffects.AreEnabled || (double)GetValue(TimeProperty) >= 0)
        {
            return;
        }

        if (_layers.Count == 0)
        {
            _layers = WeatherIcons.GetLayers(Icon);
        }

        double duration = _layers.Max(layer => layer.Animator.Duration);
        var play = new DoubleAnimation(0, duration, TimeSpan.FromMilliseconds(duration)) { FillBehavior = FillBehavior.Stop };
        RefreshRate.Apply(play, this);
        BeginAnimation(TimeProperty, play);
    }
}
