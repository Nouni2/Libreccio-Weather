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

using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibreccioWeather.Core.Background;
using LibreccioWeather.Core.Database;
using LibreccioWeather.Core.Localization;
using LibreccioWeather.Core.Locations;
using LibreccioWeather.Core.Notifications;
using LibreccioWeather.Core.Refresh;
using LibreccioWeather.Core.Settings;
using LibreccioWeather.Core.Settings.Options;
using LibreccioWeather.Core.Sources;
using LibreccioWeather.Core.Sources.OpenMeteo;
using LibreccioWeather.Motion;
using LibreccioWeather.ViewModels.Details;
using LibreccioWeather.ViewModels.Locations;
using LibreccioWeather.ViewModels.Settings;

namespace LibreccioWeather.ViewModels;

/// <summary>
/// The screens of the main window and the saved locations they show. The main screen shows the selected location; the
/// location list, the search and the settings open on top of it and go back to it.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    // A message stays for three seconds, a short snackbar duration.
    private static readonly TimeSpan SnackbarDuration = TimeSpan.FromSeconds(3);

    // Windows at least this wide show the location list as a pane beside the main screen.
    private const double LocationPaneMinWindowWidth = 640;

    private readonly OpenMeteoService _openMeteo;
    private readonly WeatherRefresher _refresher;
    private readonly LocationRepository _locationRepository;
    private readonly WeatherRepository _weatherRepository;
    private readonly SettingsManager _settings;
    private readonly string _regionCode;
    private readonly WeatherUpdateJob _updateJob;
    private readonly Stack<ObservableObject> _backStack = new();

    // Screens left with Back, which Forward opens again until another screen is opened.
    private readonly Stack<ObservableObject> _forwardStack = new();
    private bool _movingThroughHistory;
    private readonly DispatcherTimer _snackbarTimer;
    private List<Location> _locations = [];
    private string? _currentFormattedId;

    // While the other locations' weather is read after startup, their weather is missing from the list.
    private bool _isReadingRemainingWeather;
    private ManagementViewModel? _locationPane;
    private bool _isLandscape;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocationPaneAvailable))]
    private bool _isWideLayout;

    [ObservableProperty]
    private bool _isLocationPaneOpen;

    /// <summary>
    /// Whether the window is wider than tall, as a landscape screen is.
    /// </summary>
    [ObservableProperty]
    private bool _isLandscapeWindow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownWeatherPage))]
    private ObservableObject? _currentPage;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(
        nameof(DesktopHomeCommand), nameof(DesktopLocationsCommand), nameof(DesktopSearchCommand),
        nameof(DesktopSettingsCommand), nameof(DesktopAppearanceCommand), nameof(DesktopRefreshCommand),
        nameof(DesktopBackCommand))]
    private ObservableObject? _dialog;

    [ObservableProperty]
    private SnackbarViewModel? _snackbar;

    /// <summary>
    /// Where the current page comes from, set only while the page changes.
    /// </summary>
    [ObservableProperty]
    private PageMove _pageMove;

    /// <summary>
    /// Whether the app's screens use the dark palette. The main screen chooses its own for the location it shows.
    /// </summary>
    [ObservableProperty]
    private bool _isAppDark;

    /// <summary>
    /// The source color of the app's screens' accent colors, or null while they are off.
    /// </summary>
    [ObservableProperty]
    private int? _accentColor;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(
        nameof(DesktopHomeCommand), nameof(DesktopLocationsCommand), nameof(DesktopSearchCommand),
        nameof(DesktopSettingsCommand), nameof(DesktopAppearanceCommand), nameof(DesktopRefreshCommand),
        nameof(DesktopBackCommand))]
    private bool _isDesktopInterfaceEnabled;

    public MainViewModel(
        OpenMeteoService openMeteo,
        SourceManager sources,
        WeatherRefresher refresher,
        LocationRepository locationRepository,
        WeatherRepository weatherRepository,
        WeatherUpdateJob updateJob,
        SettingsManager settings,
        string regionCode)
    {
        _openMeteo = openMeteo;
        Sources = sources;
        _refresher = refresher;
        _locationRepository = locationRepository;
        _weatherRepository = weatherRepository;
        _settings = settings;
        _regionCode = regionCode;
        _updateJob = updateJob;
        IsDesktopInterfaceEnabled = settings.DesktopInterfaceEnabled;

        _snackbarTimer = new DispatcherTimer { Interval = SnackbarDuration };
        _snackbarTimer.Tick += (_, _) =>
        {
            _snackbarTimer.Stop();
            Snackbar = null;
        };

        // Background updates finish on another thread, so the screen is updated on the thread that built this view model.
        SynchronizationContext? uiContext = SynchronizationContext.Current;
        updateJob.LocationUpdated += (_, location) =>
        {
            if (uiContext is null)
            {
                UpdateLocation(location);
            }
            else
            {
                uiContext.Post(state => UpdateLocation(location), null);
            }
        };

        IsAppDark = Appearance.ThemeManager.IsAppDark(settings);
        AccentColor = Appearance.ThemeManager.GetAccentColor(settings);

        // A change of Windows' accent color applies at once, and so does a change of its app mode while the dark mode
        // setting follows the system; Windows reports both with the same notification.
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, args) =>
        {
            if (args.Category == Microsoft.Win32.UserPreferenceCategory.General)
            {
                uiContext?.Post(_ => FollowSystemTheme(), null);
            }
        };

        // Units and other settings change what the main screen shows, so it is built again with them.
        settings.SettingsChanged += (_, args) =>
        {
            IsAppDark = Appearance.ThemeManager.IsAppDark(settings);
            if (args is SettingsChangedEventArgs
                {
                    PropertyName: nameof(SettingsManager.DarkMode) or nameof(SettingsManager.DayNightModeForLocations),
                })
            {
                FollowThemeInDetails();
            }

            if (args is SettingsChangedEventArgs { PropertyName: nameof(SettingsManager.IsAccentColorsEnabled) })
            {
                FollowAccentColor();
            }

            if (args is SettingsChangedEventArgs
                {
                    PropertyName: nameof(SettingsManager.IsWidgetNotificationEnabled)
                        or nameof(SettingsManager.IsWidgetNotificationPersistent)
                        or nameof(SettingsManager.WidgetNotificationStyle)
                        or nameof(SettingsManager.IsWidgetNotificationTemperatureIconEnabled)
                        or nameof(SettingsManager.IsWidgetNotificationUsingFeelsLike)
                        or nameof(SettingsManager.IsTrayWeatherIconEnabled)
                        or nameof(SettingsManager.IsTrayDoubleClickEnabled)
                        or nameof(SettingsManager.TrayDoubleClickDelay)
                        or nameof(SettingsManager.TouchpadScrollSpeed)
                        or nameof(SettingsManager.IsScreenRefreshRateEnabled)
                        or nameof(SettingsManager.IsSeasonalWindowIconEnabled)
                        or nameof(SettingsManager.IsAccentColorsEnabled),
                })
            {
                return;
            }

            if (IsDesktopInterfaceEnabled != settings.DesktopInterfaceEnabled)
            {
                IsDesktopInterfaceEnabled = settings.DesktopInterfaceEnabled;
            }
            else
            {
                RebuildMainScreen();
            }

            NotifyLocationsChanged();
        };
    }

    /// <summary>
    /// Raised with the location now on screen, or null when no location is shown.
    /// </summary>
    public event EventHandler<Location?>? ShownLocationChanged;

    public IReadOnlyList<Location> Locations => _locations;

    public string? CurrentFormattedId => _currentFormattedId;

    public SettingsManager Settings => _settings;

    public OpenMeteoService OpenMeteo => _openMeteo;

    /// <summary>
    /// Every weather source, for the choices of sources and their settings.
    /// </summary>
    public SourceManager Sources { get; }

    /// <summary>
    /// Checks for new releases of the app; set once the app has started.
    /// </summary>
    public Updates.AppUpdateChecker? UpdateChecker { get; set; }

    /// <summary>
    /// The app's notifications in Windows, whose settings can block them.
    /// </summary>
    public LibreccioWeather.Notifications.WindowsNotifications? WindowsNotifications { get; init; }

    /// <summary>
    /// Sends the app's notifications, for the main screen's refresh and the samples of the debug settings.
    /// </summary>
    public LibreccioWeather.Notifications.WeatherNotifications? WeatherNotifications { get; init; }

    public string RegionCode => _regionCode;

    public string InterfaceCulture => Strings.Culture.Name;

    public WeatherViewModel? WeatherPage => FindMainScreen();

    /// <summary>
    /// The main screen while it is the screen shown; its top bar sits in the window's title bar.
    /// </summary>
    public WeatherViewModel? ShownWeatherPage => CurrentPage as WeatherViewModel;

    internal string? SelectedDailyTab { get; set; }

    internal string? SelectedHourlyTab { get; set; }

    private bool CanUseDesktopNavigation => IsDesktopInterfaceEnabled && Dialog is null;

    private bool CanRefreshFromKeyboard => Dialog is null;

    // The pane's cards show each location's weather and which one is on screen.
    private void NotifyLocationsChanged()
    {
        _locationPane?.Refresh();
    }

    /// <summary>
    /// The location list shown in the pane beside the main screen in wide windows.
    /// </summary>
    public ManagementViewModel LocationPane => _locationPane ??= new ManagementViewModel(this, isPane: true);

    /// <summary>
    /// The pane only sits beside the main screen; other screens, such as settings or the search, take the whole window.
    /// </summary>
    public bool IsLocationPaneAvailable => IsWideLayout && CurrentPage is WeatherViewModel;

    /// <summary>
    /// Follows the size of the window. Crossing into or out of a wide or landscape window lays the screen out again as
    /// if it had just opened: the pane opens in landscape, or when no location is saved, and stays folded when only one
    /// location is saved.
    /// </summary>
    public void UpdateWindowShape(double width, double height)
    {
        bool wide = width >= LocationPaneMinWindowWidth;
        bool landscape = width > height;
        IsLandscapeWindow = landscape;
        if (wide == IsWideLayout && landscape == _isLandscape)
        {
            return;
        }

        _isLandscape = landscape;
        IsLocationPaneOpen = wide && (_locations.Count == 0 || (landscape && _locations.Count != 1));
        IsWideLayout = wide;
    }

    // The list button folds and unfolds the pane where there is one, instead of opening the list as a screen.
    private bool ToggleLocationPane()
    {
        if (!IsLocationPaneAvailable)
        {
            return false;
        }

        IsLocationPaneOpen = !IsLocationPaneOpen;
        return true;
    }

    // An order editor saves its list when it is left, whichever way the screen changes.
    partial void OnCurrentPageChanged(ObservableObject? oldValue, ObservableObject? newValue)
    {
        if (oldValue is DisplayManageViewModel editor && !ReferenceEquals(oldValue, newValue))
        {
            editor.Stop();
        }
    }

    partial void OnCurrentPageChanged(ObservableObject? value)
    {
        OnPropertyChanged(nameof(IsLocationPaneAvailable));
        if (value is ManagementViewModel management)
        {
            management.Refresh();
        }

        if (!_movingThroughHistory)
        {
            _forwardStack.Clear();
        }

        NotifyLocationsChanged();
    }

    [RelayCommand(CanExecute = nameof(CanUseDesktopNavigation))]
    private void DesktopHome()
    {
        if (FindMainScreen() is { } weather)
        {
            _backStack.Clear();
            CurrentPage = weather;
        }
        else if (CurrentLocation() is { } location)
        {
            ShowLocation(location);
        }
        else
        {
            _ = DesktopLocationsAsync();
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseDesktopNavigation))]
    private async Task DesktopLocationsAsync()
    {
        if (ToggleLocationPane() || CurrentPage is ManagementViewModel)
        {
            return;
        }

        await ReloadLocationsAsync();
        NavigateDesktop(new ManagementViewModel(this));
    }

    [RelayCommand(CanExecute = nameof(CanUseDesktopNavigation))]
    private void DesktopSearch()
    {
        if (CurrentPage is not SearchViewModel)
        {
            OpenSearch();
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseDesktopNavigation))]
    private void DesktopSettings()
    {
        NavigateDesktop(SettingsPages.Root(this));
    }

    [RelayCommand(CanExecute = nameof(CanUseDesktopNavigation))]
    private void DesktopAppearance()
    {
        NavigateDesktop(SettingsPages.Appearance(this));
    }

    [RelayCommand(CanExecute = nameof(CanUseDesktopNavigation))]
    private void DesktopBack()
    {
        GoBack();
    }

    // F5 refreshes in both interfaces, as the refresh button is shown in both.
    [RelayCommand(CanExecute = nameof(CanRefreshFromKeyboard))]
    private void DesktopRefresh()
    {
        WeatherViewModel? weather = FindMainScreen();
        if (weather?.RefreshCommand.CanExecute(null) == true)
        {
            weather.RefreshCommand.Execute(null);
        }
    }

    private void NavigateDesktop(ObservableObject page)
    {
        WeatherViewModel? weather = FindMainScreen();
        _backStack.Clear();
        if (weather is not null)
        {
            _backStack.Push(weather);
        }

        CurrentPage = page;
    }

    /// <summary>
    /// Opens on the first saved location, or on the empty location list when none is saved.
    /// </summary>
    public async Task LoadAsync()
    {
        // The list is complete from the start, as saving it deletes the locations it lacks; only the weather of the
        // locations not on screen comes later, so the window does not wait for it.
        _locations = await Task.Run(async () =>
        {
            List<Location> locations = [.. await _locationRepository.GetAllLocationsAsync().ConfigureAwait(false)];
            if (locations.Count > 0)
            {
                locations[0] = await WithSavedWeatherAsync(locations[0]).ConfigureAwait(false);
            }

            return locations;
        });
        if (_locations.Count == 0)
        {
            CurrentPage = new ManagementViewModel(this);
            ShownLocationChanged?.Invoke(this, null);
        }
        else
        {
            ShowLocation(_locations[0]);
            if (_locations.Count > 1)
            {
                _ = ReadRemainingWeatherAsync([.. _locations.Skip(1)]);
            }
        }
    }

    private async Task ReadRemainingWeatherAsync(List<Location> locations)
    {
        _isReadingRemainingWeather = true;
        try
        {
            Dictionary<string, Location> read = await Task.Run(async () =>
            {
                Dictionary<string, Location> withWeather = [];
                foreach (Location location in locations)
                {
                    withWeather[location.FormattedId] = await WithSavedWeatherAsync(location).ConfigureAwait(false);
                }

                return withWeather;
            });

            // The list may have changed meanwhile, and a refresh may already have brought newer weather.
            for (int i = 0; i < _locations.Count; i++)
            {
                if (_locations[i].Weather is null && read.TryGetValue(_locations[i].FormattedId, out Location? saved))
                {
                    _locations[i] = _locations[i] with { Weather = saved.Weather };
                }
            }
        }
        finally
        {
            _isReadingRemainingWeather = false;
        }

        if (CurrentPage is ManagementViewModel management)
        {
            management.Refresh();
        }

        NotifyLocationsChanged();
        OnPropertyChanged(nameof(Locations));
    }

    // Reads the saved weather of a location opened before it was read, which takes less time than a screen without
    // weather and the refresh it would start.
    private Location WithWeatherRead(Location location)
    {
        if (!_isReadingRemainingWeather || location.Weather is not null)
        {
            return location;
        }

        Location read = Task.Run(() => WithSavedWeatherAsync(location)).GetAwaiter().GetResult();
        int index = _locations.FindIndex(item => item.FormattedId == location.FormattedId);
        if (index >= 0)
        {
            _locations[index] = read;
        }

        return read;
    }

    private async Task<Location> WithSavedWeatherAsync(Location location)
    {
        return location with
        {
            Weather = await _weatherRepository.GetWeatherByLocationIdAsync(location.FormattedId).ConfigureAwait(false),
        };
    }

    public void NavigateTo(ObservableObject page)
    {
        if (CurrentPage is not null)
        {
            _backStack.Push(CurrentPage);
        }

        ShowPage(page, forward: true);
    }

    // A deeper screen comes from the end and the screen before it from the start. The location list lies on the other
    // side of the main screen.
    private void ShowPage(ObservableObject page, bool forward)
    {
        bool isListBesideMainScreen = (CurrentPage, page) is (WeatherViewModel, ManagementViewModel) or (ManagementViewModel, WeatherViewModel);
        PageMove = forward != isListBesideMainScreen ? PageMove.FromEnd : PageMove.FromStart;
        try
        {
            CurrentPage = page;
        }
        finally
        {
            PageMove = PageMove.None;
        }
    }

    // Another location on the main screen keeps the screen and only changes what it shows.
    private void ShowMainScreen(WeatherViewModel weather)
    {
        if (CurrentPage is null or WeatherViewModel)
        {
            CurrentPage = weather;
        }
        else
        {
            ShowPage(weather, forward: false);
        }
    }

    /// <summary>
    /// Goes back to the previous screen. The location list opened at first launch goes to the main screen once a
    /// location is selected.
    /// </summary>
    public void GoBack()
    {
        if (_backStack.Count > 0)
        {
            ObservableObject? left = CurrentPage;
            MoveThroughHistory(_backStack.Pop(), forward: false);
            if (left is not null)
            {
                _forwardStack.Push(left);
            }
        }
        else if (CurrentLocation() is { } current)
        {
            ShowLocation(current);
        }
        else if (IsDesktopInterfaceEnabled && CurrentPage is not ManagementViewModel)
        {
            _ = DesktopLocationsAsync();
        }
    }

    public bool CanGoBack => _backStack.Count > 0 || _currentFormattedId is not null;

    /// <summary>
    /// The mouse's back button. It closes an open dialog, and otherwise goes back like the back arrow, which the main
    /// screen does not have.
    /// </summary>
    public void BrowseBack()
    {
        if (Dialog is not null)
        {
            CloseDialog();
        }
        else if (CurrentPage is DetailsViewModel { IsMenuOpen: true } details)
        {
            // Back closes the page menu before it leaves the screen.
            details.CloseMenuCommand.Execute(null);
        }
        else if (CurrentPage is not WeatherViewModel && CanGoBack)
        {
            GoBack();
        }
    }

    /// <summary>
    /// The mouse's forward button. It opens again the screen that was left with Back.
    /// </summary>
    public void BrowseForward()
    {
        if (Dialog is null && _forwardStack.Count > 0)
        {
            if (CurrentPage is not null)
            {
                _backStack.Push(CurrentPage);
            }

            MoveThroughHistory(_forwardStack.Pop(), forward: true);
        }
    }

    private void MoveThroughHistory(ObservableObject page, bool forward)
    {
        _movingThroughHistory = true;
        try
        {
            ShowPage(page, forward);
        }
        finally
        {
            _movingThroughHistory = false;
        }
    }

    public void OpenLocationList()
    {
        if (ToggleLocationPane())
        {
            return;
        }

        _ = OpenLocationListAsync();
    }

    // Refreshes since the list was read changed the stored weather that each card summarises.
    private async Task OpenLocationListAsync()
    {
        await ReloadLocationsAsync();
        NavigateTo(new ManagementViewModel(this));
    }

    public void OpenSearch()
    {
        NavigateTo(new SearchViewModel(_openMeteo, Sources, _settings.DefaultForecastSource, ChooseFromSearch, GoBack));
    }

    // A chosen place first shows its weather sources. Saving adds the place with them; dismissing stays on the search.
    private void ChooseFromSearch(Location location)
    {
        ShowDialog(new SecondarySourcesDialogViewModel(this, location, chosen =>
        {
            CloseDialog();
            if (chosen is not null)
            {
                _ = AddFromSearchAsync(chosen);
            }
        }));
    }

    public void OpenSettings()
    {
        NavigateTo(SettingsPages.Root(this));
    }

    /// <summary>
    /// Opens a location's alerts, scrolled to an alert, or to the first one without it.
    /// </summary>
    public void OpenAlerts(Location location, string? alertId)
    {
        location = _locations.FirstOrDefault(item => item.FormattedId == location.FormattedId) ?? location;
        NavigateTo(new AlertsViewModel(this, location, alertId));
    }

    /// <summary>
    /// Does what a clicked notification asks: opens its location, or the first one when it names none, its alerts or the
    /// errors of a failed update, or stops the notifications of new releases. A location deleted since leaves the screen
    /// as it is.
    /// </summary>
    public void OpenFromNotification(NotificationArguments arguments)
    {
        switch (arguments.Action)
        {
            case NotificationAction.ShowUpdateErrors:
                LibreccioWeather.Notifications.UpdateErrorFile.Open();
                return;
            case NotificationAction.StopAppUpdates:
                // The location list offers the checks until its question is answered, which this does.
                _settings.IsAppUpdateCheckPromptAlreadyAsked = true;
                _settings.IsAppUpdateCheckEnabled = false;
                _settings.IsAppUpdateCheckStoppedFromNotification = true;
                RebuildOpenScreens();
                return;
        }

        Location? location = arguments.LocationId is { } id
            ? _locations.FirstOrDefault(item => item.FormattedId == id)
            : _locations.FirstOrDefault();
        if (location is null)
        {
            return;
        }

        CloseDialog();
        ShowLocation(location);
        if (arguments.Action == NotificationAction.ShowAlerts)
        {
            OpenAlerts(location, arguments.AlertId);
        }
    }

    /// <summary>
    /// Runs the background update job now, choosing its locations as a scheduled run does. Nothing starts while it is
    /// already running.
    /// </summary>
    public void ForceWeatherUpdate()
    {
        _ = _updateJob.RunAsync();
    }

    /// <summary>
    /// Opens the detail screen of a location on a day and a page. A location without daily forecast has none.
    /// </summary>
    public void OpenDetails(Location location, int? dailyIndex, DetailScreen? screen)
    {
        location = _locations.FirstOrDefault(item => item.FormattedId == location.FormattedId) ?? location;
        if (location.Weather is not { DailyForecast.Count: > 0 })
        {
            return;
        }

        NavigateTo(new DetailsViewModel(this, location, dailyIndex, screen));
    }

    /// <summary>
    /// Shows a location on the main screen, replacing every screen opened on top of it.
    /// </summary>
    public void ShowLocation(Location location)
    {
        location = WithWeatherRead(_locations.FirstOrDefault(item => item.FormattedId == location.FormattedId) ?? location);

        // The location already on the main screen keeps its screen, and any refresh running on it.
        if (location.FormattedId == _currentFormattedId
            && FindMainScreen() is { } shown && shown.LocationFormattedId == location.FormattedId)
        {
            _backStack.Clear();
            ShowMainScreen(shown);
            return;
        }

        // The header counts from the temperature it showed for the previous location.
        int headerTemperature = FindMainScreen()?.HeaderTemperature ?? 0;
        _backStack.Clear();
        _currentFormattedId = location.FormattedId;
        WeatherViewModel weather = new(_refresher, this, location, headerTemperature);
        ShowMainScreen(weather);
        ShownLocationChanged?.Invoke(this, location);
        RefreshIfOutdated(weather, location);
    }

    // A location's weather is refreshed when its screen opens only once it is older than the update interval allows,
    // or 1.5 hours when background updates are off, or older than the last language change, since its weather texts
    // are then in the previous language. Weather that is still valid is shown as it is.
    private void RefreshIfOutdated(WeatherViewModel weather, Location location)
    {
        DateTimeOffset languageUpdateTime = DateTimeOffset.FromUnixTimeMilliseconds(_settings.LanguageUpdateLastTimestamp);
        if (location.Weather is not { } saved
            || !saved.IsValid(_settings.UpdateInterval.Validity)
            || saved.Base.RefreshTime < languageUpdateTime)
        {
            // The listed errors may no longer apply once the new refresh starts.
            if (Dialog is RefreshErrors.RefreshErrorDetailsDialogViewModel)
            {
                CloseDialog();
            }

            weather.RefreshCommand.Execute(null);
        }
    }

    public void ShowSnackbar(string text, string? actionText = null, Action? action = null)
    {
        _snackbarTimer.Stop();
        Snackbar = new SnackbarViewModel(text, actionText, action is null ? null : () =>
        {
            _snackbarTimer.Stop();
            Snackbar = null;
            action();
        });
        _snackbarTimer.Start();
    }

    public void ShowDialog(ObservableObject dialog)
    {
        Dialog = dialog;
    }

    public void CloseDialog()
    {
        Dialog = null;
    }

    /// <summary>
    /// Whether the location on the main screen is being refreshed, during which the list cannot change.
    /// </summary>
    public bool IsRefreshing => FindMainScreen()?.IsLoading == true;

    /// <summary>
    /// The same place from the same forecast source is only saved once.
    /// </summary>
    public bool LocationExists(Location location)
    {
        return _locations.Any(item => item.Longitude == location.Longitude
            && item.Latitude == location.Latitude
            && item.ForecastSource == location.ForecastSource);
    }

    /// <summary>
    /// Saves a location whose preferences changed, such as its sources or its name. A new forecast source changes its
    /// identifier, which the saved location and its weather follow; the main screen follows it when it showed it.
    /// </summary>
    public async Task<bool> UpdateLocationPreferencesAsync(Location newLocation, Location oldLocation)
    {
        int index = _locations.FindIndex(item => item.FormattedId == oldLocation.FormattedId);
        if (index < 0)
        {
            return false;
        }

        if (!await _locationRepository.UpdateAsync(newLocation, oldLocation.FormattedId))
        {
            ShowSnackbar(Strings.Get("location_save_failed"));
            return false;
        }

        _locations[index] = newLocation;
        if (_currentFormattedId == oldLocation.FormattedId)
        {
            _currentFormattedId = newLocation.FormattedId;
            ReplaceMainScreen();
        }

        if (CurrentPage is ManagementViewModel management)
        {
            management.Refresh();
        }

        NotifyLocationsChanged();
        OnPropertyChanged(nameof(Locations));
        return true;
    }

    public async Task MoveLocationAsync(int from, int to)
    {
        if (from == to)
        {
            return;
        }

        List<Location> locations = [.. _locations];
        Location moved = locations[from];
        locations.RemoveAt(from);
        locations.Insert(to, moved);
        if (await TrySaveLocationsAsync(locations))
        {
            NotifyLocationsChanged();
        }
    }

    /// <summary>
    /// Deletes a location. When it was on the main screen, the first remaining location takes its place.
    /// </summary>
    public async Task<Location> DeleteLocationAsync(int index)
    {
        Location location = _locations[index];
        _locations = [.. _locations.Where((_, position) => position != index)];
        if (_currentFormattedId == location.FormattedId)
        {
            _currentFormattedId = _locations.FirstOrDefault()?.FormattedId;
            ReplaceMainScreen();
        }

        await _locationRepository.DeleteAsync(location.FormattedId);
        NotifyLocationsChanged();
        return location;
    }

    public async Task<bool> AddLocationAsync(Location location, int? index = null)
    {
        if (_locations.Any(item => item.FormattedId == location.FormattedId))
        {
            return false;
        }

        List<Location> locations = [.. _locations];
        locations.Insert(index ?? locations.Count, location);
        if (!await TrySaveLocationsAsync(locations))
        {
            return false;
        }

        if (_currentFormattedId is null)
        {
            _currentFormattedId = location.FormattedId;
            ReplaceMainScreen();
        }

        NotifyLocationsChanged();
        return true;
    }

    private async Task<bool> TrySaveLocationsAsync(List<Location> locations)
    {
        IReadOnlyList<Location> saved = await _locationRepository.AddAllAsync(locations);
        if (saved.Count != locations.Count)
        {
            ShowSnackbar(Strings.Get("location_save_failed"));
            return false;
        }

        // A background refresh may have replaced weather while the new order was being saved.
        _locations = [.. saved.Select(location =>
            _locations.FirstOrDefault(current => current.FormattedId == location.FormattedId) ?? location)];
        OnPropertyChanged(nameof(Locations));
        return true;
    }

    /// <summary>
    /// Reads every saved location again with its stored weather, which a refresh may have changed.
    /// </summary>
    public async Task ReloadLocationsAsync()
    {
        _locations = await LoadLocationsWithWeatherAsync();
        NotifyLocationsChanged();
    }

    /// <summary>
    /// Switches to another language at once, or back to the Windows language with null. Translated text is read when
    /// each screen is built, so every open screen is built again.
    /// </summary>
    public void ChangeLanguage(string? languageCode)
    {
        Strings.Culture = AppLanguages.Resolve(languageCode, System.Globalization.CultureInfo.CurrentUICulture);

        // The setting raises SettingsChanged, which builds the main screen again in the new language.
        _settings.Language = languageCode;

        RebuildOpenScreens();
        OnPropertyChanged(nameof(InterfaceCulture));
    }

    /// <summary>
    /// Builds the main screen and every other open screen again, so settings read when a screen is built take effect.
    /// </summary>
    public void RecreateAllScreens()
    {
        RebuildMainScreen();
        RebuildOpenScreens();
    }

    /// <summary>
    /// Builds every open screen but the main one again, for settings changed elsewhere than on their own screen.
    /// </summary>
    public void RebuildOpenScreens()
    {
        List<ObservableObject> screens = [.. _backStack.Reverse().Select(Rebuilt)];
        _backStack.Clear();
        foreach (ObservableObject screen in screens)
        {
            _backStack.Push(screen);
        }

        if (CurrentPage is not null)
        {
            CurrentPage = Rebuilt(CurrentPage);
        }
    }

    private ObservableObject Rebuilt(ObservableObject screen)
    {
        switch (screen)
        {
            case SettingsPageViewModel settingsPage:
                return settingsPage.Rebuild();
            case ManagementViewModel management:
                management.Refresh();
                return management;
            case DetailsViewModel details:
                return details.Rebuild();
            default:
                return screen;
        }
    }

    private async Task AddFromSearchAsync(Location location)
    {
        GoBack();
        await AddWithMessageAsync(location);
    }

    /// <summary>
    /// Adds a location unless the same place is saved, and says which happened.
    /// </summary>
    public async Task AddWithMessageAsync(Location location)
    {
        if (LocationExists(location))
        {
            ShowSnackbar(Strings.Get("location_message_already_exists"));
        }
        else
        {
            if (!await AddLocationAsync(location))
            {
                return;
            }

            if (CurrentPage is ManagementViewModel management)
            {
                management.Refresh();
            }

            ShowSnackbar(Strings.Get("location_message_added"));
        }
    }

    internal void UpdateLocation(Location location)
    {
        int index = _locations.FindIndex(item => item.FormattedId == location.FormattedId);
        if (index >= 0)
        {
            _locations[index] = location;
        }

        if (FindMainScreen() is { } shown && shown.LocationFormattedId == location.FormattedId
            && !ReferenceEquals(shown.ShownLocation, location))
        {
            shown.UpdateLocation(location);
        }

        if (CurrentPage is ManagementViewModel management)
        {
            management.Refresh();
        }

        foreach (DetailsViewModel details in _backStack.Concat(_forwardStack).Append(CurrentPage)
            .OfType<DetailsViewModel>().Distinct())
        {
            details.UpdateLocation(location);
        }

        NotifyLocationsChanged();
        OnPropertyChanged(nameof(Locations));
    }

    private void FollowSystemTheme()
    {
        FollowAccentColor();
        if (_settings.DarkMode != DarkMode.System)
        {
            return;
        }

        bool dark = Appearance.ThemeManager.IsAppDark(_settings);
        if (dark != IsAppDark)
        {
            IsAppDark = dark;
            RebuildMainScreen();
            FollowThemeInDetails();
        }
    }

    private void FollowAccentColor()
    {
        int? accent = Appearance.ThemeManager.GetAccentColor(_settings);
        if (accent != AccentColor)
        {
            AccentColor = accent;
            FollowThemeInDetails();
        }
    }

    // Open detail screens keep their place, so they choose their palette again instead of being built again.
    private void FollowThemeInDetails()
    {
        foreach (DetailsViewModel details in _backStack.Concat(_forwardStack).Append(CurrentPage)
            .OfType<DetailsViewModel>().Distinct())
        {
            details.FollowAppTheme();
        }
    }

    /// <summary>
    /// Builds the main screen again with the current settings, for settings that do not raise SettingsChanged.
    /// </summary>
    public void RebuildMainScreen()
    {
        if (CurrentLocation() is null)
        {
            return;
        }

        ReplaceMainScreen();
    }

    // The main screen is the bottom of the back stack, or the current screen when nothing is open on top of it.
    private void ReplaceMainScreen()
    {
        Location? current = CurrentLocation();
        WeatherViewModel? previous = FindMainScreen();
        WeatherViewModel? replacement = current is null
            ? null
            : new WeatherViewModel(_refresher, this, current, previous?.HeaderTemperature ?? 0);
        List<ObservableObject> screens = [.. _backStack.Reverse()];
        if (screens.Count > 0 && screens[0] is WeatherViewModel)
        {
            screens.RemoveAt(0);
        }

        if (CurrentPage is WeatherViewModel)
        {
            CurrentPage = replacement;
        }
        else if (replacement is not null)
        {
            screens.Insert(0, replacement);
        }

        _backStack.Clear();
        foreach (ObservableObject screen in screens)
        {
            _backStack.Push(screen);
        }

        ShownLocationChanged?.Invoke(this, current);
        if (replacement is null || current is null)
        {
            return;
        }

        if (previous is not null && previous.IsLoading && previous.LocationFormattedId == current.FormattedId)
        {
            replacement.FollowRefresh(previous);
        }
        else
        {
            RefreshIfOutdated(replacement, current);
        }
    }

    private WeatherViewModel? FindMainScreen()
    {
        return CurrentPage as WeatherViewModel ?? _backStack.OfType<WeatherViewModel>().FirstOrDefault();
    }

    private Location? CurrentLocation()
    {
        return _locations.FirstOrDefault(location => location.FormattedId == _currentFormattedId);
    }

    // SQLite reads run synchronously even through their asynchronous methods, so the reading runs on a worker thread
    // and the interface keeps drawing meanwhile.
    private Task<List<Location>> LoadLocationsWithWeatherAsync()
    {
        return Task.Run(async () =>
        {
            List<Location> locations = [];
            foreach (Location location in await _locationRepository.GetAllLocationsAsync().ConfigureAwait(false))
            {
                locations.Add(await WithSavedWeatherAsync(location).ConfigureAwait(false));
            }

            return locations;
        });
    }
}
