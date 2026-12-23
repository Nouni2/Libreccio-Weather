<div align="center">

<img src="assets/icons/icon.svg" alt="Libreccio Weather logo" width="128">

# Libreccio Weather

[![Windows 11](https://img.shields.io/badge/Windows-0078D4?logo=windows&logoColor=white)](#download)
[![C#](https://img.shields.io/badge/C%23-512BD4?logo=dotnet&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/UI-WPF-512BD4)](https://learn.microsoft.com/dotnet/desktop/wpf/)
[![Licence](https://img.shields.io/github/license/Nouni2/Libreccio-Weather)](LICENCE.md)
[![Release v0.7.0](https://img.shields.io/badge/release-v0.7.0-red)](https://github.com/Nouni2/Libreccio-Weather/releases/tag/v0.7.0)

#### Libreccio Weather is an unofficial Windows port of [Breezy Weather](https://github.com/breezy-weather/breezy-weather), free and open source.

</div>

## Download

Download `0.7.0` from its [GitHub release](https://github.com/Nouni2/Libreccio-Weather/releases/tag/v0.7.0).

Libreccio Weather is developed and tested on Windows 11. Solar calculations require an x64 process.

## Screenshots

<p align="center">
  <img src="assets/images/main.gif" alt="The main screen refreshing, with its cards coming in over the animated weather" width="90%">
</p>

<p align="center">
  <img src="assets/images/second.png" alt="The hourly forecast and the current condition cards" width="49%">
  <img src="assets/images/details.png" alt="The Sun and Moon detail page with its altitude chart" width="49%">
</p>

<details>
<summary><b>More screenshots and animations</b></summary>

<br>

| Scrolling | Opening a card | Location pane |
|:---:|:---:|:---:|
| <img src="assets/images/scroll.gif" alt="The main screen scrolling down through the forecasts and condition cards"> | <img src="assets/images/details.gif" alt="A sun card opening the Sun and Moon detail page"> | <img src="assets/images/pane.gif" alt="The location pane closing and opening beside the main screen"> |

| Tokyo | Cape Town | Phoenix |
|:---:|:---:|:---:|
| <img src="assets/images/tokyo.png" alt="The main screen for Tokyo"> | <img src="assets/images/cape-town.png" alt="The main screen for Cape Town"> | <img src="assets/images/phoenix.png" alt="The main screen for Phoenix"> |

| Locations | Settings | Mistray |
|:---:|:---:|:---:|
| <img src="assets/images/locations.png" alt="The list of saved locations"> | <img src="assets/images/settings.png" alt="The settings home"> | <img src="assets/images/tray.png" alt="Mistray's daily forecast popup above the tray icon"> |

</details>

## Features

- Current weather and daily and hourly forecasts from Open-Meteo, and from Bright Sky (DWD) in Germany, with its weather alerts. Air quality and pollen depend on coverage; pollen covers Europe.
- Location search, saved locations, reordering and Undo after deletion.
- Forecast charts and daily detail pages for temperature, feels-like temperature, precipitation, wind, air quality and UV.
- Cards for current conditions, including humidity and dew point, visibility, pressure and pollen.
- Sunrise, sunset, twilight and day length from [Seasonal++](https://github.com/Nouni2/Seasonal-plus-plus); moonrise, moonset, phases and altitude charts.
- Mistray condition and temperature icons, with an optional second icon. Four popup styles: compact, multiple locations, daily and hourly.
- Background updates with a refresh interval and Battery saver setting, plus saved forecasts for offline use.
- The 66 languages Breezy Weather is translated into, laid out right to left in Arabic, Persian, Hebrew, Urdu and Central Kurdish, with localized dates and numbers and a choice of measurement units.
- A dark Material 3 interface with per-monitor scaling and animations at the monitor's refresh rate.
- An experimental desktop mode with compact controls, keyboard shortcuts and location context menus.

## Origin

I wanted a good weather app on Windows. I tried plenty of them, and none were good enough for my liking. Breezy Weather was one I really liked on Android, so I decided to port it.

## App icons

The main window uses the selected location's meteorological season for its icon, reversing seasons south of the equator. The executable keeps the non-seasonal logo.

| Non-seasonal | Spring | Summer | Autumn | Winter |
|:---:|:---:|:---:|:---:|:---:|
| <img src="assets/icons/icon.svg" alt="Non-seasonal icon" width="64"> | <img src="assets/icons/spring.svg" alt="Spring icon" width="64"> | <img src="assets/icons/summer.svg" alt="Summer icon" width="64"> | <img src="assets/icons/autumn.svg" alt="Autumn icon" width="64"> | <img src="assets/icons/winter.svg" alt="Winter icon" width="64"> |

## Scope

In `0.7.0`, you get light and dark themes and forecasts from Open-Meteo, Bright Sky in Germany, Météo-France, MET Norway and the U.S. National Weather Service. NCEI supplies temperature normals. All 17 ClimWeb sources supply alerts, and six also supply temperature normals.

The app can launch when you sign in to Windows. See the [roadmap](ROADMAP.md) for automatic location detection and Windows weather notifications.

The bundled solar DLL requires x64; you cannot use it in an ARM64 process.

## Data and privacy

You send search terms and location coordinates to [Open-Meteo](https://open-meteo.com/) when you search for a place or request weather. Read [Open-Meteo's privacy policy](https://open-meteo.com/en/terms#privacy).

Find your saved locations, weather cache and settings in `%LOCALAPPDATA%\Libreccio Weather\`. You need an internet connection to download new forecasts.

## Building from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows, using the version in [global.json](global.json).

Clone the repository:

```powershell
git clone https://github.com/Nouni2/Libreccio-Weather.git
```

Build the solution:

```powershell
dotnet build Libreccio-Weather.slnx --configuration Release
```

Run the tests:

```powershell
dotnet test --solution Libreccio-Weather.slnx --configuration Release
```

Run the application:

```powershell
dotnet run --project Libreccio-Weather.csproj --configuration Release --no-build
```

Find build output in `build/`, including copies of `native/spp.dll` for the app and tests. Run solar integration tests in an x64 process.

## Contribute

Report bugs or request features in [GitHub Issues](https://github.com/Nouni2/Libreccio-Weather/issues). Include the app and Windows versions, steps to reproduce the bug and a screenshot if it helps.

Before contributing, read [CONTRIBUTING.md](CONTRIBUTING.md) and [AGENTS.md](AGENTS.md). Use the [port map](docs/port-map.md) to find the upstream source and documented platform differences.


## Credits

Libreccio Weather reuses the library from my own [Seasonal++](https://github.com/Nouni2/Seasonal-plus-plus) project for its solar calculations.

- The [Breezy Weather](https://github.com/breezy-weather/breezy-weather) community, for the Android app and its translations (LGPL-3.0-only).
- [Open-Meteo](https://open-meteo.com/) and its data providers for weather and location search.
- [commons-suncalc](https://github.com/shred/commons-suncalc) for lunar calculations.

See [third-party notices](docs/third-party-notices.md) for artwork, font and calculation-library licences.

## Licence

See the [GNU General Public License v3.0](LICENCE.md) for Libreccio Weather's licence and [third-party notices](docs/third-party-notices.md) for bundled components.
