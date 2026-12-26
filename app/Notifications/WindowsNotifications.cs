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
using System.Runtime.Versioning;
using LibreccioWeather.Core.Localization;
using Microsoft.Win32;

namespace LibreccioWeather.Notifications;

/// <summary>
/// Shows and removes the app's notifications in Windows. Windows only accepts notifications from an app it knows; the
/// app has no installer, so it registers itself for the current user at each start.
/// </summary>
public sealed class WindowsNotifications : IDisposable
{
    // Qualified, because System also has an ApplicationIdentity.
    private const string AppId = Core.Configuration.ApplicationIdentity.InstanceName;

    // Windows keeps the class in the registry, so a debug build needs its own or it would take the clicks of the
    // installed app.
#if DEBUG
    private static readonly Guid ActivatorClassId = new("07F219CB-1ADA-4876-B45B-A79B04988FC4");
#else
    private static readonly Guid ActivatorClassId = new("473BAE5D-B044-476D-9E24-5019467952C3");
#endif

    // ERROR_NOT_FOUND, given while Windows has nothing recorded for the app.
    private const int ElementNotFound = unchecked((int)0x80070490);

    private uint? _activatorCookie;

    [SupportedOSPlatformGuard("windows10.0.17763.0")]
    private static bool IsSupported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763);

    /// <summary>
    /// Whether Windows shows the app's notifications, which its settings can turn off for the app or for every app.
    /// </summary>
    public bool IsAllowed
    {
        get
        {
            if (!IsSupported)
            {
                return false;
            }

            try
            {
                return ToastPlatform.IsEnabled(AppId);
            }
            catch (Exception exception) when (exception.HResult == ElementNotFound)
            {
                // An app that has never sent a notification has no setting, and so nothing that blocks it.
                return true;
            }
            catch (Exception exception)
            {
                Trace.TraceWarning("The notification setting could not be read: {0}", exception.Message);
                return false;
            }
        }
    }

    /// <summary>
    /// Makes the app known to Windows. The handler receives the arguments of each notification clicked, on any thread.
    /// </summary>
    public void Register(Action<string> onActivated)
    {
        if (!IsSupported)
        {
            return;
        }

        try
        {
            using (RegistryKey app = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + AppId))
            {
                app.SetValue("DisplayName", Strings.Get("desktop_app_name"));
                app.SetValue("CustomActivator", ActivatorClassId.ToString("B"));
                if (NotificationImages.GetAppIcon() is { } icon)
                {
                    app.SetValue("IconUri", icon);
                }
            }

            using (RegistryKey server = Registry.CurrentUser.CreateSubKey(
                @"Software\Classes\CLSID\" + ActivatorClassId.ToString("B") + @"\LocalServer32"))
            {
                server.SetValue(null, "\"" + ExecutablePath + "\"");
            }

            _activatorCookie = NotificationActivator.Register(ActivatorClassId, onActivated);
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("Notifications could not be registered: {0}", exception);
        }
    }

    /// <summary>
    /// Shows a notification, replacing one with the same group and tag, and returns whether Windows took it.
    /// </summary>
    /// <param name="isSilent">Whether it goes straight to the notification center, without coming up on screen.</param>
    /// <param name="expiresAt">When Windows removes it from the notification center, or null for Windows' own three
    /// days.</param>
    public bool Show(
        string group,
        string tag,
        string payload,
        bool isHighPriority = false,
        bool isSilent = false,
        DateTimeOffset? expiresAt = null)
    {
        if (!IsSupported)
        {
            return false;
        }

        try
        {
            ToastPlatform.Show(
                AppId, group, tag, payload, isHighPriority, isSilent, expiresAt > DateTimeOffset.Now ? expiresAt : null);
            return true;
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("The notification {0}/{1} could not be shown: {2}", group, tag, exception);
            return false;
        }
    }

    public void Remove(string group, string tag)
    {
        if (!IsSupported)
        {
            return;
        }

        try
        {
            ToastPlatform.Remove(AppId, group, tag);
        }
        catch (Exception exception) when (exception.HResult == ElementNotFound)
        {
            // Nothing was shown, so there is nothing to remove.
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("The notification {0}/{1} could not be removed: {2}", group, tag, exception.Message);
        }
    }

    // The registration stays, so a click on a notification still opens the app once it is closed.
    public void Dispose()
    {
        if (_activatorCookie is { } cookie)
        {
            NotificationActivator.Revoke(cookie);
            _activatorCookie = null;
        }
    }

    // Run from its library, as a debugger does, the process is .NET's own host, which would not start the app.
    private static string? ExecutablePath =>
        string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "dotnet", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(AppContext.BaseDirectory, "Libreccio-Weather.exe")
            : Environment.ProcessPath;
}
