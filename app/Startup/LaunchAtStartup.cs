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
using System.Security;
using Microsoft.Win32;

namespace LibreccioWeather.Startup;

/// <summary>
/// Whether Windows launches the app when the user signs in. Windows' own list of startup apps holds the choice, so it
/// stays right when it is changed there.
/// </summary>
internal static class LaunchAtStartup
{
    /// <summary>
    /// Given by Windows' startup entry, so the app knows to start in the tray.
    /// </summary>
    public const string Argument = "--startup";

    // Qualified, because System also has an ApplicationIdentity.
    private const string EntryName = Core.Configuration.ApplicationIdentity.InstanceName;

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Where Task Manager and Windows' settings record that a startup app is turned off, leaving its entry in place.
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using RegistryKey? run = Registry.CurrentUser.OpenSubKey(RunKey);
                using RegistryKey? approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);

                // The first byte is odd for an app turned off there.
                return run?.GetValue(EntryName) is string
                    && !(approved?.GetValue(EntryName) is byte[] { Length: > 0 } state && state[0] % 2 == 1);
            }
            catch (Exception exception) when (IsRegistryFailure(exception))
            {
                Trace.TraceWarning("The startup entry could not be read: {0}", exception.Message);
                return false;
            }
        }
    }

    /// <summary>
    /// Adds or removes the startup entry, and returns whether it worked.
    /// </summary>
    public static bool SetEnabled(bool enabled)
    {
        if (enabled && Environment.ProcessPath is null)
        {
            return false;
        }

        try
        {
            using RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled)
            {
                run.SetValue(EntryName, Command);
            }
            else
            {
                run.DeleteValue(EntryName, throwOnMissingValue: false);
            }

            // A state left from Windows' settings would keep the new entry turned off.
            using RegistryKey? approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            approved?.DeleteValue(EntryName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception exception) when (IsRegistryFailure(exception))
        {
            Trace.TraceWarning("The startup entry could not be changed: {0}", exception.Message);
            return false;
        }
    }

    /// <summary>
    /// Points an existing entry at the running executable, which moves when a new version is placed elsewhere.
    /// </summary>
    public static void UpdatePath()
    {
        if (Environment.ProcessPath is null)
        {
            return;
        }

        try
        {
            using RegistryKey? run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (run?.GetValue(EntryName) is string command && command != Command)
            {
                run.SetValue(EntryName, Command);
            }
        }
        catch (Exception exception) when (IsRegistryFailure(exception))
        {
            Trace.TraceWarning("The startup entry could not be updated: {0}", exception.Message);
        }
    }

    private static string Command => $"\"{Environment.ProcessPath}\" {Argument}";

    private static bool IsRegistryFailure(Exception exception)
    {
        return exception is IOException or SecurityException or UnauthorizedAccessException;
    }
}
