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
using System.Xml.Linq;
using LibreccioWeather.Core.Notifications;

namespace LibreccioWeather.Core.Tests.Notifications;

public class ToastPayloadTests
{
    // Windows rejects a payload over 5 KB, and XML rejects control characters, either of which would lose the alert.
    [Fact]
    public void Create_LongTextWithControlCharacters_StaysValidAndUnderWindowsLimit()
    {
        string text = "Wind\u0001 & rain <strong>\n" + string.Concat(Enumerable.Repeat("暴風雨", 5000));

        string payload = ToastPayload.Create(
            new NotificationMessage(text, text, text),
            new NotificationArguments("48.856600&2.352200&openmeteo", NotificationAction.ShowAlerts, "alert&1"));

        Assert.True(Encoding.UTF8.GetByteCount(payload) < 5 * 1024);
        List<XElement> texts = [.. XElement.Parse(payload).Descendants("text")];
        Assert.Equal(3, texts.Count);
        Assert.StartsWith("Wind & rain <strong>", texts[0].Value, StringComparison.Ordinal);
    }

    // A location's identifier contains "&", which also separates the arguments.
    [Fact]
    public void Parse_TextOfArguments_GivesTheSameArguments()
    {
        NotificationArguments arguments = new("48.856600&2.352200&openmeteo", NotificationAction.ShowAlerts, "a=b&c");

        Assert.Equal(arguments, NotificationArguments.Parse(arguments.ToText()));
        Assert.Equal(new NotificationArguments(), NotificationArguments.Parse(""));
    }
}
