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
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LibreccioWeather.Display;
using Brush = System.Windows.Media.Brush;

namespace LibreccioWeather.Motion;

/// <summary>
/// A border whose corners spring to a new shape and whose color fades to a new one. It takes its first shape and color
/// at once.
/// </summary>
public sealed class MorphBorder : Border
{
    public static readonly DependencyProperty CornersProperty = DependencyProperty.Register(
        nameof(Corners), typeof(CornerRadius), typeof(MorphBorder),
        new PropertyMetadata(default(CornerRadius), (sender, _) => ((MorphBorder)sender).OnCornersChanged()));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(MorphBorder),
        new PropertyMetadata(null, (sender, _) => ((MorphBorder)sender).OnFillChanged()));

    private static readonly DependencyProperty MorphProperty = DependencyProperty.Register(
        "Morph", typeof(double), typeof(MorphBorder),
        new PropertyMetadata(1.0, (sender, e) => ((MorphBorder)sender).UpdateCorners((double)e.NewValue)));

    private static readonly TimeSpan FadeDuration = TimeSpan.FromMilliseconds(150);

    private CornerRadius _from;

    public CornerRadius Corners
    {
        get => (CornerRadius)GetValue(CornersProperty);
        set => SetValue(CornersProperty, value);
    }

    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    private void OnCornersChanged()
    {
        if (!IsLoaded)
        {
            CornerRadius = Corners;
            return;
        }

        _from = CornerRadius;
        DoubleAnimation morph = Spring.FastSpatial.To(1, this);
        morph.From = 0;
        BeginAnimation(MorphProperty, morph);
    }

    private void UpdateCorners(double morph)
    {
        CornerRadius to = Corners;
        CornerRadius = new CornerRadius(
            Between(_from.TopLeft, to.TopLeft, morph),
            Between(_from.TopRight, to.TopRight, morph),
            Between(_from.BottomRight, to.BottomRight, morph),
            Between(_from.BottomLeft, to.BottomLeft, morph));
    }

    // The spring swings past its end, but a corner cannot be negative.
    private static double Between(double from, double to, double morph)
    {
        return Math.Max(0, from + (to - from) * morph);
    }

    private void OnFillChanged()
    {
        if (!IsLoaded || Background is not SolidColorBrush current || Fill is not SolidColorBrush next)
        {
            Background = Fill;
            return;
        }

        var brush = new SolidColorBrush(current.Color);
        var fade = new ColorAnimation(next.Color, FadeDuration);
        RefreshRate.Apply(fade, this);
        AnimationEffects.Apply(fade);
        brush.BeginAnimation(SolidColorBrush.ColorProperty, fade);
        Background = brush;
    }
}
