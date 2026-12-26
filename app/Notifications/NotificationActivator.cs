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

using System.Runtime.InteropServices;

namespace LibreccioWeather.Notifications;

/// <summary>
/// One field a user filled in a notification.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct NotificationUserInputData
{
    [MarshalAs(UnmanagedType.LPWStr)]
    public string Key;

    [MarshalAs(UnmanagedType.LPWStr)]
    public string Value;
}

/// <summary>
/// Windows' INotificationActivationCallback, called when a notification is clicked. It is public because COM only sees
/// public types.
/// </summary>
[ComImport]
[ComVisible(true)]
[Guid("53E31837-6600-4A81-9395-75CFFE746F94")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface INotificationActivationCallback
{
    void Activate(
        [In, MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
        [In, MarshalAs(UnmanagedType.LPWStr)] string invokedArgs,
        [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 3)] NotificationUserInputData[] data,
        [In, MarshalAs(UnmanagedType.U4)] uint dataCount);
}

/// <summary>
/// Receives the clicks on the app's notifications. While the app runs, Windows calls the object registered here; when
/// it does not, Windows starts the executable named in the registry and calls it once it has registered.
/// </summary>
[ComVisible(true)]
[ClassInterface(ClassInterfaceType.None)]
public sealed class NotificationActivator : INotificationActivationCallback
{
    private const uint LocalServer = 4;
    private const uint MultipleUse = 1;

    private readonly Action<string> _onActivated;

    private NotificationActivator(Action<string> onActivated)
    {
        _onActivated = onActivated;
    }

    /// <summary>
    /// Registers the receiver of clicks for this process and returns the cookie that revokes it.
    /// </summary>
    internal static uint Register(Guid classId, Action<string> onActivated)
    {
        Marshal.ThrowExceptionForHR(CoRegisterClassObject(
            in classId, new ClassFactory(new NotificationActivator(onActivated)), LocalServer, MultipleUse, out uint cookie));
        return cookie;
    }

    internal static void Revoke(uint cookie)
    {
        _ = CoRevokeClassObject(cookie);
    }

    public void Activate(string appUserModelId, string invokedArgs, NotificationUserInputData[] data, uint dataCount)
    {
        _onActivated(invokedArgs ?? "");
    }

    [DllImport("ole32.dll")]
    private static extern int CoRegisterClassObject(
        in Guid classId, [MarshalAs(UnmanagedType.IUnknown)] object factory, uint context, uint flags, out uint cookie);

    [DllImport("ole32.dll")]
    private static extern int CoRevokeClassObject(uint cookie);

    [ComImport]
    [Guid("00000001-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IClassFactory
    {
        [PreserveSig]
        int CreateInstance(IntPtr outer, ref Guid interfaceId, out IntPtr instance);

        [PreserveSig]
        int LockServer([MarshalAs(UnmanagedType.Bool)] bool isLocked);
    }

    private sealed class ClassFactory(NotificationActivator activator) : IClassFactory
    {
        private const int Success = 0;
        private const int NoAggregation = unchecked((int)0x80040110);

        public int CreateInstance(IntPtr outer, ref Guid interfaceId, out IntPtr instance)
        {
            instance = IntPtr.Zero;
            if (outer != IntPtr.Zero)
            {
                return NoAggregation;
            }

            IntPtr unknown = Marshal.GetIUnknownForObject(activator);
            try
            {
                return Marshal.QueryInterface(unknown, in interfaceId, out instance);
            }
            finally
            {
                Marshal.Release(unknown);
            }
        }

        public int LockServer(bool isLocked)
        {
            return Success;
        }
    }
}
