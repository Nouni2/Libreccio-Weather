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
using LibreccioWeather.Localization;
using LibreccioWeather.Startup;

namespace LibreccioWeather.ViewModels;

/// <summary>
/// Asks once whether the app should launch when the user signs in to Windows. Closing the question counts as a no.
/// </summary>
public sealed class LaunchAtStartupDialogViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    private LaunchAtStartupDialogViewModel(MainViewModel main)
    {
        _main = main;
        YesCommand = new RelayCommand(() => Answer(true));
        CancelCommand = new RelayCommand(() => Answer(false));
    }

    public string Title { get; } = Strings.Get("launch_at_startup_question");

    public string Content { get; } = Strings.Get("launch_at_startup_description");

    public string YesText { get; } = SystemStrings.Yes;

    public string NoText { get; } = SystemStrings.No;

    public IRelayCommand YesCommand { get; }

    public IRelayCommand CancelCommand { get; }

    /// <summary>
    /// Shows the question unless it was answered before or the app already launches at startup.
    /// </summary>
    public static void AskOnce(MainViewModel main)
    {
        if (!main.Settings.IsLaunchAtStartupPromptAlreadyAsked && !LaunchAtStartup.IsEnabled)
        {
            main.ShowDialog(new LaunchAtStartupDialogViewModel(main));
        }
    }

    private void Answer(bool enable)
    {
        _main.CloseDialog();
        _main.Settings.IsLaunchAtStartupPromptAlreadyAsked = true;
        if (!enable)
        {
            _main.ShowSnackbar(Strings.Format(
                "launch_at_startup_declined", Strings.Get("action_settings"), Strings.Get("settings_background_updates")));
        }
        else if (!LaunchAtStartup.SetEnabled(true))
        {
            _main.ShowSnackbar(Strings.Get("launch_at_startup_failed"));
        }
    }
}
