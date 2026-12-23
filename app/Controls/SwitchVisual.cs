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
using System.Windows.Media;
using LibreccioWeather.Motion;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace LibreccioWeather.Controls;

/// <summary>
/// A Material 3 switch: a 52 by 32 track whose handle springs across, stretching on the way, and grows while pressed.
/// </summary>
public sealed class SwitchVisual : FrameworkElement
{
    public static readonly DependencyProperty IsCheckedProperty = DependencyProperty.Register(
        nameof(IsChecked), typeof(bool), typeof(SwitchVisual),
        new PropertyMetadata(false, (sender, _) => ((SwitchVisual)sender).Move()));

    public static readonly DependencyProperty OffTrackProperty = RegisterBrush(nameof(OffTrack));

    public static readonly DependencyProperty OffOutlineProperty = RegisterBrush(nameof(OffOutline));

    public static readonly DependencyProperty OnTrackProperty = RegisterBrush(nameof(OnTrack));

    public static readonly DependencyProperty OnHandleProperty = RegisterBrush(nameof(OnHandle));

    private static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        "Position", typeof(double), typeof(SwitchVisual),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty HandleSizeProperty = DependencyProperty.Register(
        "HandleSize", typeof(double), typeof(SwitchVisual),
        new FrameworkPropertyMetadata(OffHandle, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double TrackWidth = 52;
    private const double TrackHeight = 32;
    private const double OutlineWidth = 2;
    private const double OffHandle = 16;
    private const double CheckedHandle = 24;
    private const double PressedHandle = 28;

    // How much longer the handle gets halfway across.
    private const double Stretch = 0.35;

    public bool IsChecked
    {
        get => (bool)GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    public Brush? OffTrack
    {
        get => (Brush?)GetValue(OffTrackProperty);
        set => SetValue(OffTrackProperty, value);
    }

    /// <summary>
    /// The outline and the handle while off.
    /// </summary>
    public Brush? OffOutline
    {
        get => (Brush?)GetValue(OffOutlineProperty);
        set => SetValue(OffOutlineProperty, value);
    }

    public Brush? OnTrack
    {
        get => (Brush?)GetValue(OnTrackProperty);
        set => SetValue(OnTrackProperty, value);
    }

    public Brush? OnHandle
    {
        get => (Brush?)GetValue(OnHandleProperty);
        set => SetValue(OnHandleProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        return new Size(TrackWidth, TrackHeight);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == Press.IsPressedProperty)
        {
            Move();
        }
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        double position = (double)GetValue(PositionProperty);
        double shade = Math.Clamp(position, 0, 1);
        var outline = new Pen(Mix(OffOutline, OnTrack, shade), OutlineWidth);
        drawingContext.DrawRoundedRectangle(
            Mix(OffTrack, OnTrack, shade), outline,
            new Rect(OutlineWidth / 2, OutlineWidth / 2, TrackWidth - OutlineWidth, TrackHeight - OutlineWidth),
            TrackHeight / 2 - OutlineWidth / 2, TrackHeight / 2 - OutlineWidth / 2);

        // Longest halfway; where the spring swings past an end, the handle is pressed flat against it instead.
        double stretch = Math.Clamp(4 * position * (1 - position), -0.5, 1) * Stretch;
        double size = (double)GetValue(HandleSizeProperty);
        double centerX = TrackHeight / 2 + (TrackWidth - TrackHeight) * position;
        drawingContext.DrawEllipse(
            Mix(OffOutline, OnHandle, shade), null, new Point(centerX, TrackHeight / 2),
            size / 2 * (1 + stretch), size / 2 * (1 - stretch / 2));
    }

    private static DependencyProperty RegisterBrush(string name)
    {
        return DependencyProperty.Register(
            name, typeof(Brush), typeof(SwitchVisual),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    }

    private void Move()
    {
        double position = IsChecked ? 1 : 0;
        double size = Press.GetIsPressed(this) ? PressedHandle : IsChecked ? CheckedHandle : OffHandle;
        if (IsLoaded)
        {
            BeginAnimation(PositionProperty, Spring.FastSpatial.To(position, this));
            BeginAnimation(HandleSizeProperty, Spring.FastSpatial.To(size, this));
        }
        else
        {
            SetValue(PositionProperty, position);
            SetValue(HandleSizeProperty, size);
        }
    }

    private static SolidColorBrush Mix(Brush? from, Brush? to, double amount)
    {
        Color start = (from as SolidColorBrush)?.Color ?? Colors.Transparent;
        Color end = (to as SolidColorBrush)?.Color ?? Colors.Transparent;
        byte Channel(byte first, byte second) => (byte)Math.Round(first + (second - first) * amount);
        var brush = new SolidColorBrush(Color.FromArgb(
            Channel(start.A, end.A), Channel(start.R, end.R), Channel(start.G, end.G), Channel(start.B, end.B)));
        brush.Freeze();
        return brush;
    }
}
