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

using LibreccioWeather.Core.Locations;
using LibreccioWeather.Core.Sources.OpenMeteo;

namespace LibreccioWeather.Core.Tests.Sources;

public sealed class OpenMeteoServiceTests
{
    [Theory]
    [InlineData("discontinued_model", "best_match")]
    [InlineData("discontinued_model,ecmwf_ifs", "ecmwf_ifs")]
    public void GetWeatherModels_UnknownModel_FallsBackToBestMatchOnlyWhenNoneIsLeft(string saved, string expected)
    {
        Location location = new()
        {
            TimeZone = TimeZoneInfo.Utc,
            Parameters = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                [OpenMeteoService.Id] = new Dictionary<string, string> { ["weatherModels"] = saved },
            },
        };

        Assert.Equal([expected], OpenMeteoService.GetWeatherModels(location).Select(model => model.Id));
    }
}
