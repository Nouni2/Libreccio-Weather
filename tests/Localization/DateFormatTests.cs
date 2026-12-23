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

using LibreccioWeather.Core.Localization;

namespace LibreccioWeather.Core.Tests.Localization;

public sealed class DateFormatTests
{
    [Theory]
    [InlineData("d MMMM", false)]
    [InlineData("MMMM d", true)]
    [InlineData("d 'de' MMMM", false)]
    [InlineData("MMMM'ren' d'a'", true)]
    [InlineData("'d' MMMM d", true)]
    public void PutsMonthFirst_QuotedWords_AreNotFields(string pattern, bool expected)
    {
        Assert.Equal(expected, DateFormat.PutsMonthFirst(pattern));
    }

    [Theory]
    [InlineData("dd/MM/yyyy", "dd'/'MM", false)]
    [InlineData("MM/dd/yyyy", "MM'/'dd", true)]
    [InlineData("yyyy-MM-dd", "MM'-'dd", true)]
    public void ShortPattern_LeavesOutYear(string id, string expected, bool monthFirst)
    {
        DateFormat format = DateFormat.GetInstance(id)!;
        Assert.Equal(expected, format.ShortPattern);
        Assert.Equal(monthFirst, format.IsMonthFirst);
    }
}
