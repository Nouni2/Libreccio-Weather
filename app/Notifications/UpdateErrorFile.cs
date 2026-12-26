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
using System.Text;
using LibreccioWeather.Core.Background;
using LibreccioWeather.Core.Sources;
using LibreccioWeather.Diagnostics;
using LibreccioWeather.ViewModels.RefreshErrors;
using ApplicationIdentity = LibreccioWeather.Core.Configuration.ApplicationIdentity;

namespace LibreccioWeather.Notifications;

/// <summary>
/// The file listing the errors of the last failed background update, which its notification opens.
/// </summary>
internal static class UpdateErrorFile
{
    // The app's folder in the user's temporary files, which Windows may clear like any cache.
    private static readonly string FilePath = Path.Combine(
        Path.GetTempPath(), ApplicationIdentity.DataDirectoryName, "libreccioweather_update_errors.txt");

    /// <summary>
    /// Writes the errors under the location they concern, replacing those of an earlier update.
    /// </summary>
    public static void Write(IEnumerable<IGrouping<string, UpdateFailure>> failuresByLocation, SourceManager sources)
    {
        StringBuilder text = new("Errors during refresh\n\n");
        foreach (IGrouping<string, UpdateFailure> failures in failuresByLocation)
        {
            text.Append("\n! ").Append(failures.First().Location.GetPlace(showCurrentPositionInPriority: true)).Append('\n');
            foreach (UpdateFailure failure in failures)
            {
                text.Append("  - ")
                    .Append(failure.Error is { } error ? RefreshErrorHelp.GetMessage(error, sources) : failure.Message)
                    .Append('\n');
            }
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, text.ToString());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("The update errors could not be saved to {0}: {1}", FilePath, exception.Message);
        }
    }

    public static void Open()
    {
        CrashLogs.Open(FilePath);
    }
}
