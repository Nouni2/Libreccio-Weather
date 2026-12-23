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
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LibreccioWeather.Display;
using Brush = System.Windows.Media.Brush;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace LibreccioWeather.Motion;

/// <summary>
/// How an element answers a press.
/// </summary>
public enum PressFeedback
{
    None,

    /// <summary>
    /// A ripple alone, for rows and for elements that already move by themselves.
    /// </summary>
    Ripple,

    /// <summary>
    /// A ripple, and a squash of a few pixels, for wide cards.
    /// </summary>
    Card,

    /// <summary>
    /// A ripple, and a deep squash, for buttons.
    /// </summary>
    Button,
}

/// <summary>
/// Material's ripple, a squash that springs back when released, and a command run on release instead of on press, so
/// that the press can be seen.
/// </summary>
public static class Press
{
    public static readonly DependencyProperty FeedbackProperty = DependencyProperty.RegisterAttached(
        "Feedback", typeof(PressFeedback), typeof(Press), new PropertyMetadata(PressFeedback.None, OnFeedbackChanged));

    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(Press), new PropertyMetadata(null));

    public static readonly DependencyProperty CommandParameterProperty = DependencyProperty.RegisterAttached(
        "CommandParameter", typeof(object), typeof(Press), new PropertyMetadata(null));

    public static readonly DependencyProperty RippleBrushProperty = DependencyProperty.RegisterAttached(
        "RippleBrush", typeof(Brush), typeof(Press), new PropertyMetadata(null));

    // Inherited, so a switch inside a pressed card can answer the press too.
    public static readonly DependencyProperty IsPressedProperty = DependencyProperty.RegisterAttached(
        "IsPressed", typeof(bool), typeof(Press),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    // How far the pointer may move before a press becomes a drag.
    private const double DragDistance = 12;

    private static Session? _session;

    public static PressFeedback GetFeedback(DependencyObject element) => (PressFeedback)element.GetValue(FeedbackProperty);

    public static void SetFeedback(DependencyObject element, PressFeedback value) => element.SetValue(FeedbackProperty, value);

    public static ICommand? GetCommand(DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject element, ICommand? value) => element.SetValue(CommandProperty, value);

    public static object? GetCommandParameter(DependencyObject element) => element.GetValue(CommandParameterProperty);

    public static void SetCommandParameter(DependencyObject element, object? value) => element.SetValue(CommandParameterProperty, value);

    /// <summary>
    /// The ripple's color, or null for the primary color.
    /// </summary>
    public static Brush? GetRippleBrush(DependencyObject element) => (Brush?)element.GetValue(RippleBrushProperty);

    public static void SetRippleBrush(DependencyObject element, Brush? value) => element.SetValue(RippleBrushProperty, value);

    public static bool GetIsPressed(DependencyObject element) => (bool)element.GetValue(IsPressedProperty);

    public static void SetIsPressed(DependencyObject element, bool value) => element.SetValue(IsPressedProperty, value);

    private static void OnFeedbackChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not FrameworkElement element)
        {
            return;
        }

        element.PreviewMouseLeftButtonDown -= OnPreviewMouseDown;
        if ((PressFeedback)e.NewValue != PressFeedback.None)
        {
            element.PreviewMouseLeftButtonDown += OnPreviewMouseDown;
        }
    }

    private static void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (BelongsToChild(e.OriginalSource as DependencyObject, element)
            || (GetCommand(element) is { } command && !command.CanExecute(GetCommandParameter(element)))
            || PresentationSource.FromVisual(element)?.RootVisual is not UIElement root)
        {
            return;
        }

        _session?.End();
        _session = new Session(element, root, e);
    }

    // A button, a field or another pressable element inside this one takes the press for itself.
    private static bool BelongsToChild(DependencyObject? source, FrameworkElement element)
    {
        while (source is not null && source != element)
        {
            if (source is ButtonBase or TextBoxBase or RangeBase || GetFeedback(source) != PressFeedback.None)
            {
                return true;
            }

            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }

        return false;
    }

    // One press, from button down to button up. The window's root is listened to, because a button that captures the
    // mouse keeps the release from reaching the elements of its own template.
    private sealed class Session
    {
        private readonly FrameworkElement _element;
        private readonly UIElement _root;
        private readonly Point _start;
        private readonly bool _isTouch;
        private readonly RippleAdorner? _ripple;
        private readonly ScaleTransform? _scale;
        private bool _ended;

        public Session(FrameworkElement element, UIElement root, MouseButtonEventArgs e)
        {
            _element = element;
            _root = root;
            _start = e.GetPosition(root);
            _isTouch = e.StylusDevice is not null;
            _root.AddHandler(Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler(OnMouseUp), true);
            _root.AddHandler(Mouse.PreviewMouseMoveEvent, new MouseEventHandler(OnMouseMove), true);
            SetIsPressed(element, true);
            if (!AnimationEffects.AreEnabled)
            {
                return;
            }

            _ripple = RippleAdorner.Show(element, e.GetPosition(element));
            _scale = GetScale(element);
            if (_scale is not null)
            {
                Size squash = GetSquash(element);
                _scale.BeginAnimation(ScaleTransform.ScaleXProperty, Spring.Squash.To(squash.Width, element));
                _scale.BeginAnimation(ScaleTransform.ScaleYProperty, Spring.Squash.To(squash.Height, element));
            }
        }

        public void End()
        {
            if (_ended)
            {
                return;
            }

            _ended = true;
            _session = null;
            _root.RemoveHandler(Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler(OnMouseUp));
            _root.RemoveHandler(Mouse.PreviewMouseMoveEvent, new MouseEventHandler(OnMouseMove));
            _element.ClearValue(IsPressedProperty);
            _ripple?.Release();
            _scale?.BeginAnimation(ScaleTransform.ScaleXProperty, Spring.JellyWidth.To(1, _element));
            _scale?.BeginAnimation(ScaleTransform.ScaleYProperty, Spring.JellyHeight.To(1, _element));
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
            {
                return;
            }

            bool inside = _element.IsLoaded && new Rect(_element.RenderSize).Contains(e.GetPosition(_element));
            End();
            if (!inside || GetCommand(_element) is not { } command)
            {
                return;
            }

            // Run once the release has been handled everywhere, as the command may replace the element.
            object? parameter = GetCommandParameter(_element);
            _ = _element.Dispatcher.InvokeAsync(() =>
            {
                if (command.CanExecute(parameter))
                {
                    command.Execute(parameter);
                }
            });
        }

        // A release outside the window is only seen when the pointer comes back. A drag is not a press: with a finger
        // it scrolls the page, and on an element without a command it moves the element.
        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Released
                || ((_isTouch || GetCommand(_element) is null) && (e.GetPosition(_root) - _start).Length > DragDistance))
            {
                End();
            }
        }

        // An element that already has a transform moves by itself, and is left alone.
        private static ScaleTransform? GetScale(FrameworkElement element)
        {
            if (GetFeedback(element) == PressFeedback.Ripple || element.ActualWidth <= 0 || element.ActualHeight <= 0)
            {
                return null;
            }

            if (element.RenderTransform is ScaleTransform { IsFrozen: false } existing)
            {
                return existing;
            }

            if (!element.RenderTransform.Value.IsIdentity)
            {
                return null;
            }

            var scale = new ScaleTransform();
            element.RenderTransformOrigin = new Point(0.5, 0.5);
            element.RenderTransform = scale;
            return scale;
        }

        // A card gives in by a few pixels whatever its size. A wide button flattens and bulges at its sides, and a
        // square one shrinks evenly.
        private static Size GetSquash(FrameworkElement element)
        {
            double width = element.ActualWidth;
            double height = element.ActualHeight;
            if (GetFeedback(element) == PressFeedback.Card)
            {
                return new Size(Math.Max(0.94, 1 - 10 / width), Math.Max(0.9, 1 - 7 / height));
            }

            return width > height * 1.3 ? new Size(1 + Math.Min(0.05, 3 / width), 0.86) : new Size(0.86, 0.86);
        }
    }

    // Drawn over the element, clipped to its corners. The circle grows from the pointer while its center moves to the
    // element's.
    private sealed class RippleAdorner : Adorner
    {
        private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
            "Progress", typeof(double), typeof(RippleAdorner),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly TimeSpan GrowDuration = TimeSpan.FromMilliseconds(225);
        private static readonly TimeSpan FadeInDuration = TimeSpan.FromMilliseconds(75);
        private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(150);

        private const double PressedOpacity = 0.1;
        private const double ExtraRadius = 10;

        private readonly AdornerLayer _layer;
        private readonly Point _origin;
        private readonly Brush _brush;
        private readonly long _shownAt = Environment.TickCount64;

        private RippleAdorner(FrameworkElement element, AdornerLayer layer, Point origin, Brush brush)
            : base(element)
        {
            _layer = layer;
            _origin = origin;
            _brush = brush;
            IsHitTestVisible = false;
            IsClipEnabled = true;
            Opacity = 0;
        }

        public static RippleAdorner? Show(FrameworkElement element, Point origin)
        {
            if (AdornerLayer.GetAdornerLayer(element) is not { } layer
                || (GetRippleBrush(element) ?? element.TryFindResource("PrimaryBrush")) is not Brush brush)
            {
                return null;
            }

            var ripple = new RippleAdorner(element, layer, origin, brush);
            layer.Add(ripple);
            CompositionTarget.Rendering += ripple.OnRendering;
            var grow = new DoubleAnimation(0, 1, GrowDuration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            var fadeIn = new DoubleAnimation(0, PressedOpacity, FadeInDuration);
            RefreshRate.Apply(grow, element);
            RefreshRate.Apply(fadeIn, element);
            ripple.BeginAnimation(ProgressProperty, grow);
            ripple.BeginAnimation(OpacityProperty, fadeIn);
            return ripple;
        }

        /// <summary>
        /// Fades out, after the circle has finished growing, so a quick click shows a whole ripple.
        /// </summary>
        public void Release()
        {
            double left = GrowDuration.TotalMilliseconds - (Environment.TickCount64 - _shownAt);
            var fadeOut = new DoubleAnimation(PressedOpacity, 0, FadeOutDuration)
            {
                BeginTime = TimeSpan.FromMilliseconds(Math.Max(0, left)),
            };
            RefreshRate.Apply(fadeOut, AdornedElement);
            fadeOut.Completed += (_, _) =>
            {
                CompositionTarget.Rendering -= OnRendering;
                _layer.Remove(this);
            };

            // Composed onto the fade in, which runs on until this one starts.
            BeginAnimation(OpacityProperty, fadeOut, HandoffBehavior.Compose);
        }

        // An adorner only follows its element when layout runs, which a squash or a slide does not cause.
        private void OnRendering(object? sender, EventArgs e)
        {
            if (_layer.GetAdorners(AdornedElement) is not null)
            {
                _layer.Update(AdornedElement);
            }
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            Size size = AdornedElement.RenderSize;
            double progress = (double)GetValue(ProgressProperty);
            double start = Math.Max(size.Width, size.Height) * 0.3;
            double end = Math.Sqrt(size.Width * size.Width + size.Height * size.Height) / 2 + ExtraRadius;
            double radius = start + (end - start) * progress;
            var center = new Point(
                _origin.X + (size.Width / 2 - _origin.X) * progress,
                _origin.Y + (size.Height / 2 - _origin.Y) * progress);
            drawingContext.PushClip(RoundedRectangle(size, (AdornedElement as Border)?.CornerRadius ?? default));
            drawingContext.DrawEllipse(_brush, null, center, radius, radius);
            drawingContext.Pop();
        }

        private static StreamGeometry RoundedRectangle(Size size, CornerRadius corners)
        {
            double limit = Math.Min(size.Width, size.Height) / 2;
            double topLeft = Math.Min(corners.TopLeft, limit);
            double topRight = Math.Min(corners.TopRight, limit);
            double bottomRight = Math.Min(corners.BottomRight, limit);
            double bottomLeft = Math.Min(corners.BottomLeft, limit);
            var geometry = new StreamGeometry();
            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(new Point(topLeft, 0), true, true);
                context.LineTo(new Point(size.Width - topRight, 0), false, false);
                Corner(context, new Point(size.Width, topRight), topRight);
                context.LineTo(new Point(size.Width, size.Height - bottomRight), false, false);
                Corner(context, new Point(size.Width - bottomRight, size.Height), bottomRight);
                context.LineTo(new Point(bottomLeft, size.Height), false, false);
                Corner(context, new Point(0, size.Height - bottomLeft), bottomLeft);
                context.LineTo(new Point(0, topLeft), false, false);
                Corner(context, new Point(topLeft, 0), topLeft);
            }

            geometry.Freeze();
            return geometry;
        }

        private static void Corner(StreamGeometryContext context, Point end, double radius)
        {
            context.ArcTo(end, new Size(radius, radius), 0, false, SweepDirection.Clockwise, false, false);
        }
    }
}
