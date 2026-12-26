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

using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LibreccioWeather.Core.Settings;

namespace LibreccioWeather.Notifications;

/// <summary>
/// The images of notifications as files, because Windows draws notifications itself and cannot read the images inside the
/// executable.
/// </summary>
internal static class NotificationImages
{
    private static readonly string Folder = Path.Combine(Path.GetDirectoryName(SettingsManager.DefaultPath)!, "notifications");

    /// <summary>
    /// The path of a weather icon's file from the path of its resource, or null without one.
    /// </summary>
    public static string? GetWeatherIcon(string? resourcePath)
    {
        if (resourcePath is null)
        {
            return null;
        }

        using Stream stream = Open(resourcePath);
        using MemoryStream content = new();
        stream.CopyTo(content);
        return Save(resourcePath[(resourcePath.LastIndexOf('/') + 1)..], content.ToArray());
    }

    /// <summary>
    /// The path of the app's icon, all in white, as a PNG, the format Windows reads for the app's name line. Windows shows
    /// the negative of an icon of a single color that stands out too little from the notification, which turned the blue
    /// icon orange.
    /// </summary>
    public static string? GetAppIcon()
    {
        using Stream stream = Open("pack://application:,,,/assets/icons/icon.ico");
        BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(ToWhite(decoder.Frames.MaxBy(frame => frame.PixelWidth)!)));
        using MemoryStream content = new();
        encoder.Save(content);
        return Save("app.png", content.ToArray());
    }

    // Only the colors change: each pixel keeps its opacity, and so the shape its smooth edges.
    private static BitmapSource ToWhite(BitmapSource image)
    {
        const int BytesPerPixel = 4;
        const int AlphaOffset = 3;
        FormatConvertedBitmap source = new(image, PixelFormats.Bgra32, null, 0);
        int stride = source.PixelWidth * BytesPerPixel;
        byte[] pixels = new byte[stride * source.PixelHeight];
        source.CopyPixels(pixels, stride, 0);
        for (int i = 0; i < pixels.Length; i++)
        {
            if (i % BytesPerPixel != AlphaOffset)
            {
                pixels[i] = byte.MaxValue;
            }
        }

        return BitmapSource.Create(
            source.PixelWidth, source.PixelHeight, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
    }

    private static Stream Open(string resourcePath)
    {
        return Application.GetResourceStream(new Uri(resourcePath, UriKind.Absolute)).Stream;
    }

    private static string? Save(string name, byte[] content)
    {
        string path = Path.Combine(Folder, name);
        try
        {
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(content))
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(path, content);
            }

            return path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("The notification image {0} could not be saved: {1}", path, exception.Message);
            return null;
        }
    }
}
