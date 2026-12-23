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
using System.Windows.Media.Animation;
using Size = System.Windows.Size;

namespace LibreccioWeather.Motion;

/// <summary>
/// Folds its child open and closed: what is below makes room while the child slides down and fades in.
/// </summary>
public sealed class FoldPanel : Decorator
{
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
        nameof(IsOpen), typeof(bool), typeof(FoldPanel),
        new PropertyMetadata(false, (sender, _) => ((FoldPanel)sender).Fold()));

    // 0 while closed, 1 while open.
    private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        "Progress", typeof(double), typeof(FoldPanel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public FoldPanel()
    {
        ClipToBounds = true;
    }

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is not { } child)
        {
            return default;
        }

        // The spring can swing below closed, where there is nothing left to fold.
        double progress = Math.Max(0, (double)GetValue(ProgressProperty));

        // Closed, the child is hidden so it takes no keyboard focus.
        child.Visibility = IsOpen || progress > 0 ? Visibility.Visible : Visibility.Collapsed;
        child.Opacity = Math.Min(1, progress);
        child.Measure(new Size(constraint.Width, double.PositiveInfinity));
        return new Size(child.DesiredSize.Width, child.DesiredSize.Height * progress);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Child is { } child)
        {
            double height = child.DesiredSize.Height;
            child.Arrange(new Rect(0, Math.Min(0, (arrangeSize.Height - height) / 2), arrangeSize.Width, height));
        }

        return arrangeSize;
    }

    private void Fold()
    {
        double progress = IsOpen ? 1 : 0;
        if (!IsLoaded)
        {
            SetValue(ProgressProperty, progress);
            return;
        }

        DoubleAnimation fold = (IsOpen ? Spring.PopHeight : Spring.Menu).To(progress, this);
        BeginAnimation(ProgressProperty, fold);
    }
}
