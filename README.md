# Glass

**A lightweight Windows screen filter for a more comfortable desktop.**

Glass places a subtle color tint over your desktop and gives you optional tools to tune the view. Choose a preset, adjust the strength, and keep the controls close by.

## Features

- **Desktop color filter** — choose a warm, cool, or neutral preset, or enter a custom hex color.
- **Sound-triggered tint** — optionally listen for loud sounds and briefly apply a cool tint. Listening is off until you start it.
- **Clarity preview** — preview blur and sharpening before enabling experimental whole-screen processing.
- **Remembers your setup** — filter color, strength, processing settings, and enabled state are saved locally.
- **Designed to stay out of the way** — pause the filter, minimize the controls, or exit at any time.

> **Note:** Blur and sharpening are experimental visual effects, not vision correction or a replacement for glasses. Edge enhancement may cause halos or discomfort.

## Requirements

- Windows 10 or later
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

Glass is a Windows desktop app built with WPF. It is not available for macOS or Linux.

## Run from source

```powershell
git clone https://github.com/ProjectHammer/HideScreen.git
cd HideScreen
dotnet run --project .\Glass\Glass.csproj
```

To build without launching the app:

```powershell
dotnet build .\Glass\Glass.csproj
```

## Privacy

- Microphone monitoring is **opt-in**. While enabled, Glass analyzes microphone input locally to detect sound levels; it does not save audio.
- Filter settings are stored on your device at `%LOCALAPPDATA%\Glass\settings.json`.
- Whole-screen blur and sharpening capture the desktop locally while those effects are enabled. Windows capture restrictions may affect this experimental feature.

## Project status

Glass is an early-stage desktop app. The color filter is the core feature; sound-triggered tint and whole-screen processing are optional extras. Feedback and focused contributions are welcome.

## License

This repository does not currently include a license file. Until one is added, do not assume the source is licensed for reuse or redistribution.
