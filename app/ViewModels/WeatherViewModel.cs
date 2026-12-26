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

using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibreccioWeather.Appearance;
using LibreccioWeather.Controls.WeatherAnimation;
using LibreccioWeather.Core.Localization;
using LibreccioWeather.Core.Locations;
using LibreccioWeather.Core.Models;
using LibreccioWeather.Core.Refresh;
using LibreccioWeather.Core.Settings.Options;
using LibreccioWeather.Core.Units;
using LibreccioWeather.ViewModels.Forecast;
using LibreccioWeather.ViewModels.WeatherCards;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;

namespace LibreccioWeather.ViewModels;

public sealed partial class WeatherViewModel : ObservableObject
{
    private const long DelayBeforeNextManualRefresh = 10_000;

    private readonly WeatherRefresher _refresher;
    private readonly MainViewModel _main;
    private readonly TemperatureUnit _temperatureUnit;
    private readonly PrecipitationUnit _precipitationUnit;
    private readonly PressureUnit _pressureUnit;
    private readonly DistanceUnit _distanceUnit;
    private readonly SpeedUnit _speedUnit;
    private Location _location;

    public bool IsCardsFadeInEnabled => _main.Settings.IsCardsFadeInEnabled;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string? _weatherText;

    [ObservableProperty]
    private string? _temperatureText;

    [ObservableProperty]
    private string? _feelsLikeText;

    [ObservableProperty]
    private string? _temperatureRangeText;

    // What a screen reader says for the temperature, the feels-like temperature and the range, with units in full.
    [ObservableProperty]
    private string? _temperatureDescription;

    [ObservableProperty]
    private string? _feelsLikeDescription;

    [ObservableProperty]
    private string? _temperatureRangeDescription;

    [ObservableProperty]
    private string? _refreshTimeText;

    [ObservableProperty]
    private string? _refreshTimeDescription;

    [ObservableProperty]
    private Brush _backgroundBrush = Brushes.Transparent;

    [ObservableProperty]
    private IReadOnlyList<object> _cards = [];

    /// <param name="headerTemperature">The temperature the header showed before this screen, rounded in the unit it
    /// was shown in, which the header counts from; 0 on a new main screen.</param>
    public WeatherViewModel(WeatherRefresher refresher, MainViewModel main, Location location, int headerTemperature = 0)
    {
        _temperatureTo = headerTemperature;
        _refresher = refresher;
        _main = main;
        _temperatureUnit = main.Settings.GetTemperatureUnit(main.RegionCode);
        _precipitationUnit = main.Settings.GetPrecipitationUnit(main.RegionCode);
        _pressureUnit = main.Settings.GetPressureUnit(main.RegionCode);
        _distanceUnit = main.Settings.GetDistanceUnit(main.RegionCode);
        _speedUnit = main.Settings.GetSpeedUnit(main.RegionCode);
        _location = location;
        TemperatureUnitText = UnitFormatting.GetNominativeUnit(_temperatureUnit);
        UpdateTheme();
        if (location.Weather is { } weather)
        {
            Show(weather);
        }
    }

    public string Place => _location.GetPlace();

    public string LocationFormattedId => _location.FormattedId;

    public Location ShownLocation => _location;

    /// <summary>
    /// Shows refreshed weather for this location.
    /// </summary>
    public void UpdateLocation(Location location)
    {
        if (ReferenceEquals(_location, location))
        {
            return;
        }

        _location = location;
        if (location.Weather is { } weather)
        {
            Show(weather);
        }
    }

    public string TemperatureUnitText { get; }

    // Hands the location to whichever app Windows associates with geo links, such as a map.
    [RelayCommand]
    private void OpenInOtherApp()
    {
        string link = "geo:" + JavaNumberText.Format(_location.Latitude) + "," + JavaNumberText.Format(_location.Longitude);
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            _main.ShowSnackbar(Strings.Get("action_open_in_other_app_no_app"));
        }
    }

    [RelayCommand]
    private void OpenLocationList()
    {
        _main.OpenLocationList();
    }

    /// <summary>
    /// A card of the current conditions opens today's page of its kind on the detail screen.
    /// </summary>
    [RelayCommand]
    private void OpenCardDetails(ConditionsCardViewModel card)
    {
        DetailScreen screen = card.Kind switch
        {
            ConditionsCardKind.Precipitation => DetailScreen.Precipitation,
            ConditionsCardKind.Wind => DetailScreen.Wind,
            ConditionsCardKind.AirQuality => DetailScreen.AirQuality,
            ConditionsCardKind.Humidity => DetailScreen.Humidity,
            ConditionsCardKind.UV => DetailScreen.UVIndex,
            ConditionsCardKind.Visibility => DetailScreen.Visibility,
            ConditionsCardKind.Pressure => DetailScreen.Pressure,
            _ => DetailScreen.Pollen,
        };
        _main.OpenDetails(_location, _location.Weather?.TodayIndex, screen);
    }

    /// <summary>
    /// Opens the edit location dialog, unless a refresh is running.
    /// </summary>
    [RelayCommand]
    private void EditLocation()
    {
        if (IsLoading)
        {
            _main.ShowSnackbar(Strings.Get("message_please_wait_refresh"));
        }
        else
        {
            _main.ShowDialog(new Locations.EditLocationDialogViewModel(_main, _location));
        }
    }

    [RelayCommand]
    private void OpenAstroDetails()
    {
        _main.OpenDetails(_location, _location.Weather?.TodayIndex, DetailScreen.SunMoon);
    }

    [RelayCommand]
    private void OpenClockDetails()
    {
        _main.OpenDetails(_location, _location.Weather?.TodayIndex, DetailScreen.Conditions);
    }

    /// <summary>
    /// Shows the result of a refresh that the screen this one replaces is still running, so the location is not
    /// requested a second time.
    /// </summary>
    public void FollowRefresh(WeatherViewModel previous)
    {
        IsLoading = true;
        previous.PropertyChanged += OnPreviousChanged;

        void OnPreviousChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(IsLoading) || previous.IsLoading)
            {
                return;
            }

            previous.PropertyChanged -= OnPreviousChanged;
            UpdateLocation(previous.ShownLocation);
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        // A refresh already running for this location is not started again.
        if (IsLoading)
        {
            return;
        }

        // The same location is not requested again within a few seconds of the last request for it.
        Core.Settings.SettingsManager settings = _main.Settings;
        if (settings.WeatherManualUpdateLastLocationId == _location.FormattedId
            && settings.WeatherManualUpdateLastTimestamp + DelayBeforeNextManualRefresh
                > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
        {
            _main.ShowSnackbar(Strings.Get("weather_message_too_frequent_refreshes"));
            return;
        }

        IsLoading = true;
        settings.WeatherManualUpdateLastTimestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        settings.WeatherManualUpdateLastLocationId = _location.FormattedId;
        _ = _main.UpdateChecker?.CheckIfEnabledAsync();
        try
        {
            Location oldLocation = _location;
            WeatherResult result = await _refresher.GetWeatherAsync(_location);
            _location = result.Location ?? (_location with { Weather = result.Weather });
            if (result.Weather is { } weather)
            {
                Show(weather);
            }

            _main.UpdateLocation(_location);

            // Alerts are for the first location. A location without earlier weather was just added and is on screen, so its
            // alerts are already seen.
            if (oldLocation.Weather is { } oldWeather
                && _main.Locations.FirstOrDefault()?.FormattedId == oldLocation.FormattedId)
            {
                _main.WeatherNotifications?.NotifyRefresh(_location, oldWeather);
            }

            RefreshErrors.RefreshErrorHelp.ShowErrors(result.Errors, _main);
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Writes the time since the last refresh again. The view calls it every minute while it is shown.
    /// </summary>
    public void UpdateRefreshTime()
    {
        DateTimeOffset? refreshTime = _location.Weather?.Base.RefreshTime;
        RefreshTimeText = refreshTime is { } time ? RelativeTimeFormatting.GetRelativeTime(time) : null;
        RefreshTimeDescription = refreshTime is { } updated
            && RelativeTimeFormatting.GetRelativeTimeInSentence(updated) is { } inSentence
            ? Strings.Format("location_last_updated_x", inSentence)
            : null;
    }

    private int _temperatureTo;

    /// <summary>
    /// The temperature the header shows, or showed last, rounded in its unit.
    /// </summary>
    public int HeaderTemperature => _temperatureTo;

    /// <summary>
    /// The number the header's temperature counts from.
    /// </summary>
    [ObservableProperty]
    private string _temperatureStartText = "0";

    /// <summary>
    /// Whether the header's temperature counts up to its value, with the element animations setting.
    /// </summary>
    public bool IsTemperatureAnimated => _main.Settings.IsElementsAnimationEnabled;

    /// <summary>
    /// Whether this location's screen uses the light palette, by the dark mode settings and whether the sun is up there.
    /// </summary>
    [ObservableProperty]
    private bool _isLightTheme;

    /// <summary>
    /// The weather animated behind the screen, or null when the main screen background is off.
    /// </summary>
    [ObservableProperty]
    private WeatherCode? _animationCondition;

    [ObservableProperty]
    private bool _animationDaylight = true;

    [ObservableProperty]
    private bool _animationDarkMode;

    /// <summary>
    /// Whether the background moves. Following the system, it moves unless Windows' animation effects are off.
    /// </summary>
    public bool AnimateBackground => _main.Settings.BackgroundAnimationMode.Id switch
    {
        "enabled" => true,
        "disabled" => false,
        _ => System.Windows.SystemParameters.ClientAreaAnimation,
    };

    private void UpdateTheme()
    {
        bool daylight = RiseProgress.IsDaylight(_location, DateTimeOffset.UtcNow);
        IsLightTheme = ThemeManager.IsLightTheme(_main.Settings, daylight);
        AnimationCondition = _main.Settings.MainScreenBackgroundEnabled ? _location.Weather?.Current?.WeatherCode : null;
        AnimationDaylight = daylight;
        AnimationDarkMode = _main.IsAppDark;

        // The refresh indicator and the title bar's tint follow the current weather even when the main screen background
        // is turned off.
        WeatherThemeBrush = MaterialWeatherThemeDelegate.GetThemeBrush(_location.Weather?.Current?.WeatherCode, daylight);
    }

    [ObservableProperty]
    private Brush _weatherThemeBrush = Brushes.Transparent;

    /// <summary>
    /// Whether an alert is in force, as the location list marks it.
    /// </summary>
    [ObservableProperty]
    private bool _hasCurrentAlerts;

    private void Show(Weather weather)
    {
        UpdateRefreshTime();
        HasCurrentAlerts = weather.CurrentAlertList.Count > 0;
        Current? current = weather.Current;
        WeatherText = current?.WeatherText is { Length: > 0 } text ? text : null;

        Core.Units.Temperature? temperature = current?.Temperature?.Value;
        // The header counts from the temperature shown before, or from 0 on a new screen, to the new one.
        if (temperature is { } shown)
        {
            int previous = _temperatureTo;
            _temperatureTo = UnitFormatting.RoundToInt(shown.ToDouble(_temperatureUnit));
            TemperatureStartText = NumberFormatting.Format(previous, 0, Strings.Culture);
        }

        TemperatureText = temperature is { } value ? UnitFormatting.FormatRounded(value, _temperatureUnit) : null;
        if (temperature is { } spoken)
        {
            TemperatureDescription = UnitFormatting.Format(spoken, _temperatureUnit, unitWidth: UnitWidth.Long);
        }

        // The feels-like temperature is only shown when it rounds to a different value.
        Core.Units.Temperature? feelsLike = current?.Temperature?.FeelsLikeTemperature;
        Core.Units.Temperature? shownFeelsLike = feelsLike is { } feels
            && (temperature is not { } actual
                || UnitFormatting.RoundToInt(actual.ToDouble(_temperatureUnit))
                    != UnitFormatting.RoundToInt(feels.ToDouble(_temperatureUnit)))
            ? feels
            : null;
        FeelsLikeText = shownFeelsLike is { } writtenFeelsLike
            ? Strings.Format("temperature_feels_like_with_unit", FormatNarrow(writtenFeelsLike))
            : null;
        FeelsLikeDescription = shownFeelsLike is { } spokenFeelsLike
            ? Strings.Get("temperature_feels_like") + Strings.Get("colon_separator")
                + UnitFormatting.Format(spokenFeelsLike, _temperatureUnit, unitWidth: UnitWidth.Long)
            : null;

        (TemperatureRangeText, TemperatureRangeDescription) = GetTemperatureRangeSummary(weather);
        UpdateTheme();
        // Hourly flags include the solar altitude when available and retain the source's flag otherwise.
        bool daylight = weather.NextHourlyForecast.FirstOrDefault()?.IsDaylight ?? true;
        BackgroundBrush = _main.Settings.MainScreenBackgroundEnabled
            ? WeatherBackground.GetBrush(current?.WeatherCode, daylight) : Brushes.Transparent;
        List<object> cards = [];

        // The alert card comes first, before the cards the settings order.
        if (AlertCardViewModel.Create(weather, _location, _main) is { } alerts)
        {
            cards.Add(alerts);
        }

        foreach (CardDisplay card in _main.Settings.CardDisplayList)
        {
            if (card == CardDisplay.Nowcast)
            {
                // The rain colors are the daylight ones only in daylight on a light screen.
                if (NowcastCardViewModel.Create(weather, _location, _precipitationUnit,
                    _main.Settings.IsTrendHorizontalLinesEnabled, AnimationDaylight && IsLightTheme) is { } nowcast)
                {
                    cards.Add(nowcast);
                }
            }
            else if (card == CardDisplay.DailyForecast && weather.DailyForecast.Count > 0)
            {
                if (ForecastCardViewModel.CreateDaily(weather, _location, _temperatureUnit, _precipitationUnit, _speedUnit, _main.Settings,
                    _main.SelectedDailyTab, tab => _main.SelectedDailyTab = tab) is { } daily)
                {
                    daily.DetailsRequested += (_, request) => _main.OpenDetails(_location, request.DailyIndex, request.Screen);
                    cards.Add(daily);
                }
            }
            else if (card == CardDisplay.HourlyForecast && weather.NextHourlyForecast.Count > 0)
            {
                if (ForecastCardViewModel.CreateHourly(weather, _location, _temperatureUnit, _precipitationUnit,
                    _speedUnit, _pressureUnit, _distanceUnit, _main.Settings,
                    _main.SelectedHourlyTab, tab => _main.SelectedHourlyTab = tab) is { } hourly)
                {
                    hourly.DetailsRequested += (_, request) => _main.OpenDetails(_location, request.DailyIndex, request.Screen);
                    cards.Add(hourly);
                }
            }
            else if (ClockCardViewModel.Create(card, _location) is { } clock)
            {
                cards.Add(clock);
            }
            else if (AstroCardViewModel.Create(card, weather, _location, _main.Settings.IsElementsAnimationEnabled) is { } astro)
            {
                cards.Add(astro);
            }
            else if (ConditionsCardViewModel.Create(card, weather, _location, _main.Settings, _main.RegionCode) is { } conditions)
            {
                cards.Add(conditions);
            }
        }

        // The footer ends the list whenever there is weather, even without cards.
        cards.Add(new FooterViewModel(_main, _location, AnimationDaylight && IsLightTheme));
        Cards = cards;
    }

    // The next two half days: last night and today before 06:00, today and tonight until 18:00,
    // then tonight and tomorrow.
    private (string? Text, string? Description) GetTemperatureRangeSummary(Weather weather)
    {
        if (weather.TodayIndex is not { } todayIndex)
        {
            return (null, null);
        }

        Daily today = weather.DailyForecast[todayIndex];
        int currentHour = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _location.TimeZone).Hour;
        bool isDayFirst;
        Core.Units.Temperature? first;
        Core.Units.Temperature? second;
        if (currentHour < 6)
        {
            isDayFirst = false;
            first = todayIndex > 0 ? weather.DailyForecast[todayIndex - 1].Night?.Temperature?.Value : null;
            second = today.Day?.Temperature?.Value;
        }
        else if (currentHour < 18)
        {
            isDayFirst = true;
            first = today.Day?.Temperature?.Value;
            second = today.Night?.Temperature?.Value;
        }
        else
        {
            isDayFirst = false;
            first = today.Night?.Temperature?.Value;
            second = weather.Tomorrow?.Day?.Temperature?.Value;
        }

        string separator = Strings.Get("colon_separator");
        List<string> parts = [];
        List<string> voiceParts = [];
        if (first is { } firstValue)
        {
            string name = Strings.Get(isDayFirst ? "daytime_short" : "nighttime_short") + separator;
            parts.Add(name + FormatNarrow(firstValue));
            voiceParts.Add(name + UnitFormatting.Format(firstValue, _temperatureUnit, UnitWidth.Narrow, UnitWidth.Long));
        }

        if (second is { } secondValue)
        {
            string name = Strings.Get(isDayFirst ? "nighttime_short" : "daytime_short") + separator;
            parts.Add(name + FormatNarrow(secondValue));
            voiceParts.Add(name + UnitFormatting.Format(secondValue, _temperatureUnit, UnitWidth.Narrow, UnitWidth.Long));
        }

        string dot = Strings.Get("dot_separator");
        return parts.Count > 0 ? (string.Join(dot, parts), string.Join(dot, voiceParts)) : (null, null);
    }

    private string FormatNarrow(Core.Units.Temperature temperature)
    {
        return UnitFormatting.Format(temperature, _temperatureUnit, UnitWidth.Narrow, UnitWidth.Narrow);
    }
}
