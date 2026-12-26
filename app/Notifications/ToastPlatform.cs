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
/// Windows' own notification functions, Windows.UI.Notifications, called through COM. .NET has no built-in way to call
/// Windows Runtime functions, and Microsoft's library for them is large and not open source.
/// </summary>
internal static class ToastPlatform
{
    private const string ManagerClass = "Windows.UI.Notifications.ToastNotificationManager";
    private const string NotificationClass = "Windows.UI.Notifications.ToastNotification";
    private const string DocumentClass = "Windows.Data.Xml.Dom.XmlDocument";
    private const string PropertyValueClass = "Windows.Foundation.PropertyValue";

    // Values of NotificationSetting and ToastNotificationPriority.
    private const int SettingEnabled = 0;
    private const int PriorityDefault = 0;
    private const int PriorityHigh = 1;

    /// <summary>
    /// Whether Windows' settings let the app's notifications through.
    /// </summary>
    public static bool IsEnabled(string appId)
    {
        return CreateNotifier(appId).GetSetting() == SettingEnabled;
    }

    public static void Show(
        string appId, string group, string tag, string payload, bool isHighPriority, bool isSilent, DateTimeOffset? expiresAt)
    {
        object document = Activate(DocumentClass);
        using (WindowsString xml = new(payload))
        {
            ((IXmlDocumentIO)document).LoadXml(xml.Handle);
        }

        IToastNotification notification =
            GetFactory<IToastNotificationFactory>(NotificationClass).CreateToastNotification((IXmlDocument)document);
        var options = (IToastNotification2)notification;
        using (WindowsString groupText = new(group))
        using (WindowsString tagText = new(tag))
        {
            options.SetGroup(groupText.Handle);
            options.SetTag(tagText.Handle);
        }

        options.SetSuppressPopup(isSilent);
        ((IToastNotification4)notification).SetPriority(isHighPriority ? PriorityHigh : PriorityDefault);
        if (expiresAt is { } time)
        {
            // Windows Runtime dates count in the same unit and from the same day as file times.
            object value = GetFactory<IPropertyValueStatics>(PropertyValueClass).CreateDateTime(time.ToFileTime());
            notification.SetExpirationTime((IDateTimeReference)value);
        }

        CreateNotifier(appId).Show(notification);
    }

    public static void Remove(string appId, string group, string tag)
    {
        using WindowsString groupText = new(group);
        using WindowsString tagText = new(tag);
        using WindowsString appIdText = new(appId);
        GetFactory<IToastNotificationManagerStatics2>(ManagerClass).GetHistory()
            .RemoveGroupedTagWithId(tagText.Handle, groupText.Handle, appIdText.Handle);
    }

    private static IToastNotifier CreateNotifier(string appId)
    {
        using WindowsString appIdText = new(appId);
        return GetFactory<IToastNotificationManagerStatics>(ManagerClass).CreateToastNotifierWithId(appIdText.Handle);
    }

    private static T GetFactory<T>(string className)
        where T : class
    {
        using WindowsString name = new(className);
        Marshal.ThrowExceptionForHR(RoGetActivationFactory(name.Handle, typeof(T).GUID, out object factory));
        return (T)factory;
    }

    private static object Activate(string className)
    {
        using WindowsString name = new(className);
        Marshal.ThrowExceptionForHR(RoActivateInstance(name.Handle, out object instance));
        return instance;
    }

    [DllImport("combase.dll")]
    private static extern int RoGetActivationFactory(
        IntPtr className, in Guid interfaceId, [MarshalAs(UnmanagedType.IUnknown)] out object factory);

    [DllImport("combase.dll")]
    private static extern int RoActivateInstance(IntPtr className, [MarshalAs(UnmanagedType.IUnknown)] out object instance);

    /// <summary>
    /// A Windows Runtime string, which Windows needs freed once it has been used.
    /// </summary>
    private sealed class WindowsString : IDisposable
    {
        public WindowsString(string text)
        {
            Marshal.ThrowExceptionForHR(WindowsCreateString(text, text.Length, out IntPtr handle));
            Handle = handle;
        }

        public IntPtr Handle { get; }

        public void Dispose()
        {
            _ = WindowsDeleteString(Handle);
        }

        [DllImport("combase.dll")]
        private static extern int WindowsCreateString(
            [MarshalAs(UnmanagedType.LPWStr)] string text, int length, out IntPtr handle);

        [DllImport("combase.dll")]
        private static extern int WindowsDeleteString(IntPtr handle);
    }

    // Each interface lists its functions in Windows' order, up to the last one used, because COM calls them by position.
    // The first three belong to every Windows Runtime interface. The ones named Unused only hold their place: their
    // parameters are left out, so they must not be called.

    [ComImport]
    [Guid("50ac103f-d235-4598-bbef-98fe4d1a3ad4")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotificationManagerStatics
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        void UnusedCreateToastNotifier();

        IToastNotifier CreateToastNotifierWithId(IntPtr applicationId);
    }

    [ComImport]
    [Guid("7ab93c52-0e48-4750-ba9d-1a4113981847")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotificationManagerStatics2
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        IToastNotificationHistory GetHistory();
    }

    [ComImport]
    [Guid("5caddc63-01d3-4c97-986f-0533483fee14")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotificationHistory
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        void UnusedRemoveGroup();

        void UnusedRemoveGroupWithId();

        void RemoveGroupedTagWithId(IntPtr tag, IntPtr group, IntPtr applicationId);
    }

    [ComImport]
    [Guid("75927b93-03f3-41ec-91d3-6e5bac1b38e7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotifier
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        void Show(IToastNotification notification);

        void UnusedHide();

        int GetSetting();
    }

    [ComImport]
    [Guid("04124b20-82c6-4229-b109-fd9ed4662b53")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotificationFactory
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        IToastNotification CreateToastNotification(IXmlDocument content);
    }

    [ComImport]
    [Guid("997e2675-059e-4e60-8b06-1760917c8b80")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotification
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        void UnusedGetContent();

        void SetExpirationTime(IDateTimeReference value);
    }

    [ComImport]
    [Guid("9dfb9fd1-143a-490e-90bf-b9fba7132de7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotification2
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        void SetTag(IntPtr value);

        void UnusedGetTag();

        void SetGroup(IntPtr value);

        void UnusedGetGroup();

        void SetSuppressPopup([MarshalAs(UnmanagedType.U1)] bool value);
    }

    [ComImport]
    [Guid("15154935-28ea-4727-88e9-c58680e2d118")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotification4
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        void UnusedGetData();

        void UnusedSetData();

        void UnusedGetPriority();

        void SetPriority(int value);
    }

    // Only passed along, so its functions are not listed.
    [ComImport]
    [Guid("f7f3a506-1e87-42d6-bcfb-b8c809fa5494")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IXmlDocument
    {
    }

    [ComImport]
    [Guid("6cd0e74e-ee65-4489-9ebf-ca43e87ba637")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IXmlDocumentIO
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        void LoadXml(IntPtr xml);
    }

    // IReference of DateTime, Windows' optional date. Only passed along, so its functions are not listed.
    [ComImport]
    [Guid("5541d8a7-497c-5aa4-86fc-7713adbf2a2c")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDateTimeReference
    {
    }

    [ComImport]
    [Guid("629bdbc8-d932-4ff4-96b9-8d96c5c1e858")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyValueStatics
    {
        void UnusedGetIids();

        void UnusedGetRuntimeClassName();

        void UnusedGetTrustLevel();

        void UnusedCreateEmpty();

        void UnusedCreateUInt8();

        void UnusedCreateInt16();

        void UnusedCreateUInt16();

        void UnusedCreateInt32();

        void UnusedCreateUInt32();

        void UnusedCreateInt64();

        void UnusedCreateUInt64();

        void UnusedCreateSingle();

        void UnusedCreateDouble();

        void UnusedCreateChar16();

        void UnusedCreateBoolean();

        void UnusedCreateString();

        void UnusedCreateInspectable();

        void UnusedCreateGuid();

        // A Windows Runtime DateTime is a structure holding this one number, and is passed as the number itself.
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object CreateDateTime(long universalTime);
    }
}
