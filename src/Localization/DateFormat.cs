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

namespace LibreccioWeather.Core.Localization;

/// <summary>
/// A numeric date format chosen in the settings instead of the selected language's own, identified by its pattern. Its
/// order of day and month also applies to dates with the month's name.
/// </summary>
public sealed class DateFormat
{
    public static IReadOnlyList<DateFormat> All { get; } =
    [
        new("dd/MM/yyyy"),
        new("dd.MM.yyyy"),
        new("dd-MM-yyyy"),
        new("MM/dd/yyyy"),
        new("yyyy-MM-dd"),
        new("yyyy/MM/dd"),
    ];

    private DateFormat(string id)
    {
        Id = id;
        char separator = id.First(character => !char.IsLetter(character));

        // Quoted, since .NET replaces a plain slash with the culture's own date separator.
        string quoted = $"'{separator}'";
        string[] fields = id.Split(separator);
        Pattern = string.Join(quoted, fields);
        ShortPattern = string.Join(quoted, fields.Where(field => field != "yyyy"));
        IsMonthFirst = PutsMonthFirst(id);
    }

    public string Id { get; }

    public string Pattern { get; }

    /// <summary>
    /// The pattern without the year.
    /// </summary>
    public string ShortPattern { get; }

    public bool IsMonthFirst { get; }

    /// <summary>
    /// The format with this identifier, or null for the selected language's own.
    /// </summary>
    public static DateFormat? GetInstance(string? id)
    {
        return All.FirstOrDefault(format => format.Id == id);
    }

    /// <summary>
    /// Whether a date pattern has the month before the day. Quoted words, such as Spanish "de", are not fields.
    /// </summary>
    public static bool PutsMonthFirst(string pattern)
    {
        string fields = string.Concat(pattern.Split('\'').Where((_, index) => index % 2 == 0));
        int month = fields.IndexOfAny(['M', 'L']);
        return month >= 0 && month < fields.IndexOf('d');
    }
}
