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

using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace LibreccioWeather.Core.Notifications;

/// <summary>
/// The XML Windows draws a notification from.
/// </summary>
public static class ToastPayload
{
    // Windows rejects a notification whose XML is over 5 KB, which an alert's description alone can exceed. It shows two
    // lines of title and four of text, so these lengths cut nothing that would be visible.
    private const int MaximumTitleLength = 150;
    private const int MaximumTextLength = 800;
    private const int MaximumSubTextLength = 100;

    /// <summary>
    /// A notification that hands its arguments to the app when clicked.
    /// </summary>
    /// <param name="imagePath">The full path of an image shown beside the text, or null.</param>
    public static string Create(NotificationMessage message, NotificationArguments arguments, string? imagePath = null)
    {
        return Write(new XElement("toast", new XAttribute("launch", arguments.ToText()), GetVisual(message, imagePath)));
    }

    /// <summary>
    /// A notification that opens a web page when it or its first button is clicked, with a second button that hands its
    /// arguments to the app.
    /// </summary>
    public static string CreateLink(
        NotificationMessage message, string link, string linkText, string buttonText, NotificationArguments buttonArguments)
    {
        return Write(new XElement(
            "toast",
            new XAttribute("activationType", "protocol"),
            new XAttribute("launch", link),
            GetVisual(message, imagePath: null),
            new XElement(
                "actions",
                new XElement(
                    "action",
                    new XAttribute("content", linkText),
                    new XAttribute("activationType", "protocol"),
                    new XAttribute("arguments", link)),
                new XElement(
                    "action",
                    new XAttribute("content", buttonText),
                    new XAttribute("arguments", buttonArguments.ToText())))));
    }

    private static XElement GetVisual(NotificationMessage message, string? imagePath)
    {
        XElement binding = new(
            "binding", new XAttribute("template", "ToastGeneric"), new XElement("text", Clean(message.Title, MaximumTitleLength)));
        if (!string.IsNullOrWhiteSpace(message.Text))
        {
            binding.Add(new XElement("text", Clean(message.Text, MaximumTextLength)));
        }

        if (!string.IsNullOrWhiteSpace(message.SubText))
        {
            binding.Add(new XElement(
                "text", new XAttribute("placement", "attribution"), Clean(message.SubText, MaximumSubTextLength)));
        }

        if (imagePath is not null)
        {
            binding.Add(new XElement(
                "image", new XAttribute("placement", "appLogoOverride"), new XAttribute("src", "file:///" + imagePath)));
        }

        return new XElement("visual", binding);
    }

    private static string Write(XElement toast)
    {
        return toast.ToString(SaveOptions.DisableFormatting);
    }

    // Weather sources can send characters XML does not allow, which would stop the whole notification.
    private static string Clean(string text, int maximumLength)
    {
        StringBuilder result = new();
        foreach (Rune rune in text.Trim().EnumerateRunes())
        {
            if (rune.IsBmp && !XmlConvert.IsXmlChar((char)rune.Value))
            {
                continue;
            }

            if (result.Length + rune.Utf16SequenceLength > maximumLength)
            {
                return result.ToString().TrimEnd() + "…";
            }

            result.Append(rune.ToString());
        }

        return result.ToString();
    }
}
