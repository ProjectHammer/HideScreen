# HideScreen
# HideScreen (Glass)

HideScreen is a small Windows desktop app for applying a transparent color tint to your screen. Its optional sound trigger can briefly show a cool tint when the microphone detects a loud sound. Experimental blur and sharpening controls are also included.

## Features

- Choose a tint with a six-digit hex color, or use the Warm, Cool, and Neutral presets.
- Adjust tint strength or pause the filter.
- Optionally listen to the first available microphone input and set its peak threshold. A detected loud sound applies a separate cool tint for five seconds.
- Preview blur and sharpening adjustments before applying them to the screen.
- Save filter settings locally between runs.

Microphone monitoring is opt-in: it starts only when you press **Start microphone**. Audio is analyzed locally to measure its peak level and is not saved. Screen frames are captured locally only while blur or sharpening is enabled; they are used for the on-screen effect and are not saved by the app.

## Requirements

- Windows
- .NET 10 SDK

The project uses WPF and Windows Forms screen capture APIs, and NAudio for microphone input.

## Build and run

From the repository root in PowerShell:

```powershell
dotnet restore .\Glass\Glass.csproj
dotnet run --project .\Glass\Glass.csproj
```

To create a Release build:

```powershell
dotnet build .\Glass\Glass.csproj --configuration Release
```

You can also open `Glass\Glass.csproj` in Visual Studio with the .NET desktop development workload installed.

## Using the app

1. Choose a color preset or enter a six-digit hex color, then select **Apply**.
2. Set the filter strength. Use **Pause filter** to turn the tint off temporarily.
3. Optionally adjust **Whole-screen blur** or **Whole-screen sharpening**. These experimental options capture and process the desktop locally; sharpening may create halos or discomfort and is not vision correction.
4. To use the sound trigger, select **Start microphone** and adjust the peak threshold. Select **Stop listening** to stop microphone monitoring and restore the normal filter.

Settings are stored at `%LOCALAPPDATA%\Glass\settings.json`.

## Repository layout

- `Glass\MainWindow.xaml` and `Glass\MainWindow.xaml.cs` — controls and application behavior
- `Glass\OverlayWindow.xaml` and `Glass\OverlayWindow.xaml.cs` — click-through desktop tint and optional blur
- `Glass\ScreenCapture.cs` and `Glass\ImageFilters.cs` — local screen capture and image processing
- `Glass\SoundLevelMonitor.cs` — microphone peak-level monitoring

## License

No license file is currently included. Unless the project author adds one, the repository does not grant permission to reuse or redistribute its contents.
