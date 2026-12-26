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

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibreccioWeather.Core.Localization;

namespace LibreccioWeather.ViewModels;

/// <summary>
/// Warns that closing the window ends the app and its notifications while the tray icon is off. Dismissing the warning
/// leaves the app open.
/// </summary>
public sealed partial class CloseWarningDialogViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly ObservableObject? _previousDialog;
    private readonly Action _closeToTray;
    private readonly Action _quit;

    /// <param name="closeToTray">Closes the window once the tray icon is on.</param>
    /// <param name="quit">Ends the app.</param>
    public CloseWarningDialogViewModel(MainViewModel main, Action closeToTray, Action quit)
    {
        _main = main;
        _previousDialog = main.Dialog;
        _closeToTray = closeToTray;
        _quit = quit;
    }

    public string Title { get; } = Strings.Get("close_warning_title");

    public string Content { get; } = Strings.Get("close_warning_content");

    public string DoNotShowAgainText { get; } = Strings.Get("notification_do_not_show_again");

    public string TurnOnTrayText { get; } = Strings.Get("close_warning_turn_on_tray");

    public string LeaveOpenText { get; } = Strings.Get("close_warning_leave_open");

    public string CloseText { get; } = Strings.Get("action_close");

    /// <summary>
    /// Whether closing the window ends the app without this warning from now on. It only counts with the choice to close.
    /// </summary>
    [ObservableProperty]
    private bool _isDoNotShowAgainChecked;

    [RelayCommand]
    private void TurnOnTray()
    {
        Dismiss();
        _main.Settings.IsWidgetNotificationEnabled = true;
        _main.RebuildOpenScreens();
        _closeToTray();
    }

    [RelayCommand]
    private void Cancel()
    {
        Dismiss();
    }

    // The dialog the warning came over, such as one with unsaved choices, comes back.
    private void Dismiss()
    {
        if (_previousDialog is null)
        {
            _main.CloseDialog();
        }
        else
        {
            _main.ShowDialog(_previousDialog);
        }
    }

    [RelayCommand]
    private void Close()
    {
        if (IsDoNotShowAgainChecked)
        {
            _main.Settings.IsCloseWarningDisabled = true;
        }

        _quit();
    }
}
