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

namespace LibreccioWeather.Motion;

/// <summary>
/// The side a new screen comes from. None shows it at once.
/// </summary>
public enum PageMove
{
    None,
    FromStart,
    FromEnd,
}

/// <summary>
/// Shows a page and moves between pages: the old one slides away while fading out, and the new one slides in from the
/// other side while fading in.
/// </summary>
public sealed class PageTransition : Grid
{
    public static readonly DependencyProperty PageProperty = DependencyProperty.Register(
        nameof(Page), typeof(object), typeof(PageTransition),
        new PropertyMetadata(null, (sender, e) => ((PageTransition)sender).Show(e.OldValue, e.NewValue)));

    // Read when the page changes, so it has to be set before the page.
    public static readonly DependencyProperty MoveProperty = DependencyProperty.Register(
        nameof(Move), typeof(PageMove), typeof(PageTransition), new PropertyMetadata(PageMove.None));

    private const double Distance = 72;

    private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan FadeInDuration = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan FadeInDelay = TimeSpan.FromMilliseconds(50);

    private ContentPresenter _current = new();
    private ContentPresenter _other = new();
    private int _transition;

    public PageTransition()
    {
        Children.Add(_other);
        Children.Add(_current);
    }

    public object? Page
    {
        get => GetValue(PageProperty);
        set => SetValue(PageProperty, value);
    }

    public PageMove Move
    {
        get => (PageMove)GetValue(MoveProperty);
        set => SetValue(MoveProperty, value);
    }

    private void Show(object? previous, object? page)
    {
        Finish();

        // Without a move the same presenter takes the page, which keeps the view of a page of the same kind, such as
        // the main screen's when another location is shown.
        if (Move == PageMove.None || previous is null || page is null || !IsLoaded || !AnimationEffects.AreEnabled)
        {
            _current.Content = page;
            return;
        }

        (_current, _other) = (_other, _current);
        SetZIndex(_current, 1);
        SetZIndex(_other, 0);
        _other.IsHitTestVisible = false;
        _current.IsHitTestVisible = true;
        _current.Content = page;

        // Positive offsets point to the end edge in both layout directions, as the layout mirrors them.
        double from = Move == PageMove.FromEnd ? Distance : -Distance;
        int transition = _transition;

        var leaving = new TranslateTransform();
        _other.RenderTransform = leaving;
        leaving.BeginAnimation(TranslateTransform.XProperty, Prepare(new DoubleAnimation(-from, FadeOutDuration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
        }));
        DoubleAnimation fadeOut = Prepare(new DoubleAnimation(1, 0, FadeOutDuration));
        fadeOut.Completed += (_, _) =>
        {
            if (transition == _transition)
            {
                _other.Content = null;
            }
        };
        _other.BeginAnimation(OpacityProperty, fadeOut);

        var entering = new TranslateTransform(from, 0);
        _current.RenderTransform = entering;
        _current.Opacity = 0;
        DoubleAnimation slide = Spring.Page.To(0, this);
        slide.Completed += (_, _) =>
        {
            if (transition == _transition)
            {
                Finish();
            }
        };
        entering.BeginAnimation(TranslateTransform.XProperty, slide);
        DoubleAnimation fadeIn = Prepare(new DoubleAnimation(1, FadeInDuration));
        fadeIn.BeginTime = FadeInDelay;
        _current.BeginAnimation(OpacityProperty, fadeIn);
    }

    // Leaves the shown page without any transform or animation, and lets go of the page that left.
    private void Finish()
    {
        _transition++;
        _other.Content = null;
        foreach (ContentPresenter presenter in new[] { _current, _other })
        {
            presenter.BeginAnimation(OpacityProperty, null);
            presenter.Opacity = 1;
            presenter.RenderTransform = Transform.Identity;
        }
    }

    private DoubleAnimation Prepare(DoubleAnimation animation)
    {
        RefreshRate.Apply(animation, this);
        return animation;
    }
}
