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
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LibreccioWeather.Display;
using Panel = System.Windows.Controls.Panel;
using Point = System.Windows.Point;

namespace LibreccioWeather.Motion;

/// <summary>
/// The edge a menu grows from when it opens.
/// </summary>
public enum GrowthEdge
{
    None,
    Top,
    Bottom,
}

/// <summary>
/// Makes elements appear and leave with an animation. An element with an item is shown while the item is not null and
/// takes it as its data context, which it keeps while it leaves, so its content stays readable until it is gone.
/// </summary>
public static class Presence
{
    public static readonly DependencyProperty ItemProperty = DependencyProperty.RegisterAttached(
        "Item", typeof(object), typeof(Presence), new PropertyMetadata(null, OnItemChanged));

    public static readonly DependencyProperty GrowsFromProperty = DependencyProperty.RegisterAttached(
        "GrowsFrom", typeof(GrowthEdge), typeof(Presence), new PropertyMetadata(GrowthEdge.None, OnGrowsFromChanged));

    private static readonly DependencyProperty IsLeavingProperty = DependencyProperty.RegisterAttached(
        "IsLeaving", typeof(bool), typeof(Presence), new PropertyMetadata(false));

    private static readonly TimeSpan FadeInDuration = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(100);

    private const double MessageRise = 56;

    public static object? GetItem(DependencyObject element) => element.GetValue(ItemProperty);

    public static void SetItem(DependencyObject element, object? value) => element.SetValue(ItemProperty, value);

    public static GrowthEdge GetGrowsFrom(DependencyObject element) => (GrowthEdge)element.GetValue(GrowsFromProperty);

    public static void SetGrowsFrom(DependencyObject element, GrowthEdge value) => element.SetValue(GrowsFromProperty, value);

    private static void OnItemChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var element = (FrameworkElement)sender;

        // A dialog on its way out still has the keyboard, and its keys must not answer it a second time.
        element.PreviewKeyDown -= OnPreviewKeyDown;
        element.PreviewKeyDown += OnPreviewKeyDown;
        if (e.NewValue is { } item)
        {
            Enter(element, item);
        }
        else
        {
            Leave(element);
        }
    }

    private static void Enter(FrameworkElement element, object item)
    {
        bool wasShown = element.IsVisible && !(bool)element.GetValue(IsLeavingProperty);
        element.SetValue(IsLeavingProperty, false);
        element.DataContext = item;
        element.IsHitTestVisible = true;
        element.Visibility = Visibility.Visible;
        if (!AnimationEffects.AreEnabled)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            return;
        }

        if (!wasShown)
        {
            element.BeginAnimation(UIElement.OpacityProperty, Fade(element, 0, 1, FadeInDuration));
        }

        // Over its scrim, a dialog is the last child and pops open from its middle; a message rises from the bottom.
        if (element is Panel { Children: [.., FrameworkElement surface] })
        {
            Pop(surface, 0.84, 0.76, new Point(0.5, 0.5), Spring.PopWidth, Spring.PopHeight);
        }
        else
        {
            var rise = new TranslateTransform(0, MessageRise);
            element.RenderTransform = rise;
            rise.BeginAnimation(TranslateTransform.YProperty, Spring.PopHeight.To(0, element));
        }
    }

    private static void Leave(FrameworkElement element)
    {
        element.IsHitTestVisible = false;
        if (!element.IsVisible || !AnimationEffects.AreEnabled)
        {
            element.Visibility = Visibility.Collapsed;
            element.DataContext = null;
            return;
        }

        element.SetValue(IsLeavingProperty, true);
        DoubleAnimation fade = Fade(element, element.Opacity, 0, FadeOutDuration);
        fade.Completed += (_, _) =>
        {
            // Shown again before it was gone.
            if ((bool)element.GetValue(IsLeavingProperty))
            {
                element.SetValue(IsLeavingProperty, false);
                element.Visibility = Visibility.Collapsed;
                element.DataContext = null;
            }
        };
        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled |= (bool)((DependencyObject)sender).GetValue(IsLeavingProperty);
    }

    private static void OnGrowsFromChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        element.IsVisibleChanged -= OnMenuVisibleChanged;
        if ((GrowthEdge)e.NewValue != GrowthEdge.None)
        {
            element.IsVisibleChanged += OnMenuVisibleChanged;
        }
    }

    private static void OnMenuVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (!element.IsVisible || !AnimationEffects.AreEnabled)
        {
            return;
        }

        element.BeginAnimation(UIElement.OpacityProperty, Fade(element, 0, 1, FadeInDuration));
        if (GetGrowsFrom(element) == GrowthEdge.Top)
        {
            Pop(element, 0.9, 0.6, new Point(0.5, 0), Spring.Menu, Spring.Menu);
        }
        else
        {
            Pop(element, 0.8, 0.6, new Point(1, 1), Spring.PopWidth, Spring.PopHeight);
        }
    }

    private static void Pop(FrameworkElement element, double width, double height, Point origin, Spring widthSpring, Spring heightSpring)
    {
        var scale = new ScaleTransform(width, height);
        element.RenderTransformOrigin = origin;
        element.RenderTransform = scale;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, widthSpring.To(1, element));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, heightSpring.To(1, element));
    }

    private static DoubleAnimation Fade(FrameworkElement element, double from, double to, TimeSpan duration)
    {
        var fade = new DoubleAnimation(from, to, duration);
        RefreshRate.Apply(fade, element);
        return fade;
    }
}
