# Heating Oil Tracker

A heating oil delivery tracker for **Windows and Android**, built with .NET MAUI. Track deliveries, monitor tank levels, analyze usage patterns, and understand your carbon footprint.

![Dashboard Screenshot](docs/Screenshot%20Dashboard.png)

## Features

### Dashboard
- **Tank Level Estimation**: Real-time estimate of remaining gallons using K-Factor with weather data (falls back to burn rate); gauge displays gallons, percentage, and eighths (e.g. 6/8ths)
- **Days Remaining**: Predicted days until tank reaches threshold
- **Low Tank Alerts**: Configurable alerts when tank level or days remaining drops below threshold
- **Refill Prediction**: Estimated date when you'll need to reorder

### Delivery Management
- **Delivery Tracking**: Record deliveries with date, gallons, price per gallon, and notes
- **Burn Rate Calculation**: Automatic gallons/day consumption tracking between deliveries
- **K-Factor Tracking**: Industry-standard efficiency metric (HDD/gallon) for each delivery
- **CSV Import/Export**: Import historical data or export for backup and analysis

### Weather Integration
- **Automatic Updates**: Weather data fetched automatically on startup when location is configured
- **Heating Degree Days (HDD)**: Historical temperature data from Open-Meteo API
- **Weather-Normalized Metrics**: Compare efficiency across years with different temperatures
- **Location Search**: Search by city name to configure your location for weather data

### Charts
- **Price History**: Track oil price trends over time
- **Burn Rate Trends**: Visualize consumption patterns
- **K-Factor Chart**: Monitor heating efficiency changes
- **Interactive Tooltips**: Crosshair tooltips for detailed data inspection
- **Zoom and Pan**: On Windows, Ctrl + scroll to zoom, drag or Shift + scroll to pan, and double-click to reset; on Android, pinch to zoom and drag to pan
- **Synchronized Zoom**: Optionally zoom and pan all charts together

### Oil Prices
- **Regional Market Prices**: Weekly residential heating oil prices from the U.S. Energy Information Administration (EIA) — requires a [free API key](https://www.eia.gov/opendata/register.php)
- **Auto-Detected Region**: EIA price region is automatically determined from your configured location (New England, Central Atlantic, Lower Atlantic, Midwest, Gulf Coast, Rocky Mountain, West Coast, or U.S. Average); can be overridden in Settings. EIA publishes no heating oil prices for Gulf Coast, Rocky Mountain, or West Coast
- **vs. National Average**: Latest regional price shown alongside the U.S. average with the dollar and percentage difference
- **Trend Analysis**: Compares the latest four prices with the four before them to classify prices as trending up, down, or stable — with week-over-week and year-over-year changes
- **Buy/Wait Suggestion**: Actionable recommendation based on the trend direction and whether your region is above or below the national average
- **Price History Chart**: About a year of prices for your region and the U.S. average; a gap from April to September is expected, as the EIA mostly surveys prices from October to March

### Cost Reports
- **Annual Summaries**: Total cost, gallons, and average price per year
- **Seasonal Breakdown**: Compare heating season vs off-season usage; season months are configurable (default Oct–Mar for Northern Hemisphere, Apr–Sep for Southern)
- **Year-over-Year Comparison**: Table with deliveries, gallons, cost, and average price per gallon

### Carbon Footprint
- **CO₂ Emissions Tracking**: Calculates emissions using EPA standard (22.38 lbs CO₂/gallon)
- **Weather-Normalized Emissions**: CO₂/HDD for comparing across different winters
- **Seasonal Carbon Breakdown**: Heating season vs off-season emissions
- **Offset Cost Estimator**: Estimated cost to neutralize emissions ($15-$50/ton range)

### Settings
- **Tank Configuration**: Set tank capacity for accurate level estimates
- **Location Settings**: Search and set your location for weather data
- **Reminder Thresholds**: Set gallon and days-remaining alert thresholds
- **Heating Season**: Configure start and end months to match your climate (Northern or Southern Hemisphere)
- **Regional Settings**: Display currency, temperature unit, and fuel type
- **Kassandra Sync**: Sync data across devices through a self-hosted server (requires [building from source](#build-from-source))
- **EIA API Key**: Enables the Oil Prices page
- **EIA Price Region**: Override the auto-detected region for oil price lookups
- **App Version**: Displayed at the bottom of the Settings page

### Reference Guide
- **In-App Documentation**: Explains all calculations (HDD, K-Factor, burn rate, carbon footprint)
- **Links to Resources**: External links for further reading on heating efficiency and carbon offsets

## Tech Stack

- .NET 9 and .NET MAUI (Android and Windows)
- LiveCharts2 for charting
- CsvHelper for CSV operations
- Open-Meteo API for weather data and geocoding
- EIA API v2 for heating oil prices

| Project | Purpose |
|---------|---------|
| `HeatingOilTracker.Maui` | The Windows and Android app |
| `HeatingOilTracker.Core` | Models, calculations, and data services |
| `HeatingOilTracker.Server` | Optional self-hosted sync server |
| `HeatingOilTracker.Tests` | Unit tests |

## Installation

Download the latest version from the [Releases](https://github.com/bernpuc/HeatingOilTracker/releases/latest) page.

### Windows

Run `HeatingOilTrackerMaui.x.x.x.Installer.exe`. It creates Start Menu and Desktop shortcuts and can be uninstalled from **Apps & Features**. The installer is unsigned, so SmartScreen may warn: choose **More info**, then **Run anyway**.

### Android

Open `com.bernpuc.heatingoiltracker-Signed.apk` on your device and allow installation from unknown sources if prompted.

v2.0.0 was signed with a different key, so newer versions cannot be installed over it. Uninstalling it deletes its data: export your deliveries first, then import them into the new version.

## Build from Source

### Prerequisites

- Windows 10/11
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- MAUI workload: `dotnet workload install maui`
- Android SDK, for Android builds

### Configure

The app needs a `Secrets.cs` file to compile:

```powershell
git clone https://github.com/bernpuc/HeatingOilTracker.git
cd HeatingOilTracker
Copy-Item HeatingOilTracker.Maui/Secrets.template.cs HeatingOilTracker.Maui/Secrets.cs
```

To use sync, set `KassandraSyncBaseUrlWindows` and `KassandraSyncBaseUrlAndroid` in `Secrets.cs` to the address of your own [sync server](HeatingOilTracker.Server/README.md). Sync is optional: everything else works without a reachable server.

### Build, run, and test

```powershell
# Run on Windows
dotnet build -t:Run -f net9.0-windows10.0.19041.0 HeatingOilTracker.Maui/HeatingOilTracker.Maui.csproj

# Build for Android
dotnet build HeatingOilTracker.Maui -f net9.0-android

# Run the tests
dotnet test HeatingOilTracker.Tests
```

See [BUILDING.md](HeatingOilTracker.Maui/BUILDING.md) for how to build the Windows installer and a signed APK.

## Data Storage

Data is stored locally on each device in a `data.json` file. Its location is shown under **Data File Location** in Settings. Use **Deliveries** > **Export** to save a copy of your deliveries as CSV.

## CSV Import Format

Import deliveries from **Deliveries** > **Import**. The file needs a header row; `Notes` is optional, and rows with a date that already has a delivery are skipped.

```csv
Date,Gallons,Price Per Gallon,Notes
2026-01-15,175.0,3.25,Winter fill
2026-02-10,160.0,3.35,
```

## Key Calculations

| Metric | Formula | Description |
|--------|---------|-------------|
| HDD | max(0, 65 - avg temp) | Heating Degree Days per day |
| K-Factor | HDD / Gallons | Efficiency metric (higher = better) |
| Tank Estimate | HDD / K-Factor | Gallons used since last fill |
| Burn Rate | Gallons / Days | Average daily consumption (fallback) |
| CO₂ | Gallons × 22.38 | Pounds of CO₂ emitted |
| Offset Cost | CO₂ tons × $15-$50 | Estimated carbon offset cost |

## License

MIT License
