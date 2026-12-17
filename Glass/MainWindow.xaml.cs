using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NAudio;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FlowDirection = System.Windows.FlowDirection;
using FontFamily = System.Windows.Media.FontFamily;
using Point = System.Windows.Point;

namespace Glass;

public partial class MainWindow : Window
{
    private const int PreviewWidth = 720;
    private const int PreviewHeight = 220;
    private const int PreviewStride = PreviewWidth * 4;
    private const string DefaultColorHex = "F5C96B";
    private const double DefaultFilterStrength = 24;
    private const string SoundTriggeredColorHex = "A9C7FF";
    private const double SoundTriggeredStrengthPercent = 18;
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Glass",
        "settings.json");

    private readonly OverlayWindow _overlay;
    private readonly SoundLevelMonitor _soundMonitor = new();
    private readonly DispatcherTimer _coolTintTimer = new()
    {
        Interval = TimeSpan.FromSeconds(5)
    };
    private bool _filterEnabled = true;
    private bool _soundTriggerActive;
    private string _appliedColorHex = DefaultColorHex;

    public MainWindow(OverlayWindow overlay)
    {
        _overlay = overlay;
        _overlay.CaptureFailed += Overlay_CaptureFailed;
        InitializeComponent();
        ApplyCurrentFilter();
        UpdateCalibrationPreview();
        SoundThresholdValueText.Text = $"{SoundThresholdSlider.Value:0}%";
        _soundMonitor.SetThresholdPercent(SoundThresholdSlider.Value);
        _soundMonitor.LevelChanged += SoundMonitor_LevelChanged;
        _soundMonitor.LoudSoundDetected += SoundMonitor_LoudSoundDetected;
        _soundMonitor.CaptureFailed += SoundMonitor_CaptureFailed;
        _coolTintTimer.Tick += CoolTintTimer_Tick;
        Closed += MainWindow_Closed;
    }

    public void RestoreSettings()
    {
        if (!File.Exists(SettingsPath))
        {
            return;
        }

        try
        {
            var settings = JsonSerializer.Deserialize<SavedSettings>(File.ReadAllText(SettingsPath));
            if (settings is null ||
                !IsValidColorHex(settings.ColorHex) ||
                settings.FilterStrength is < 0 or > 70 ||
                settings.Blur is < 0 or > 16 ||
                settings.Sharpen is < 0 or > 2)
            {
                throw new JsonException("The saved settings contain invalid values.");
            }

            _filterEnabled = false;
            _overlay.SetFilterEnabled(false);
            ColorHexTextBox.Text = settings.ColorHex;
            _appliedColorHex = settings.ColorHex;
            FilterStrengthSlider.Value = settings.FilterStrength;
            BlurSlider.Value = settings.Blur;
            SharpenSlider.Value = settings.Sharpen;
            _filterEnabled = settings.FilterEnabled;
            UpdateOverlayMode();
            ToggleFilterButton.Content = _filterEnabled ? "Pause filter" : "Turn filter on";
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or JsonException)
        {
            System.Windows.MessageBox.Show(
                this,
                $"Saved settings could not be loaded. Default settings will be used.\n\n{exception.Message}",
                "Screen filter settings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryReadColor(out _))
        {
            ValidationMessage.Visibility = Visibility.Visible;
            return;
        }

        ValidationMessage.Visibility = Visibility.Collapsed;
        _appliedColorHex = ColorHexTextBox.Text.Trim().TrimStart('#');
        UpdateOverlayMode();
    }

    private void WarmPreset_Click(object sender, RoutedEventArgs e)
    {
        ApplyPreset("F5C96B", 24);
    }

    private void CoolPreset_Click(object sender, RoutedEventArgs e)
    {
        ApplyPreset("A9C7FF", 18);
    }

    private void NeutralPreset_Click(object sender, RoutedEventArgs e)
    {
        ApplyPreset("D9D9D9", 12);
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyPreset("F5C96B", 24);
        BlurSlider.Value = 0;
        SharpenSlider.Value = 0;
        _filterEnabled = true;
        UpdateOverlayMode();
        ToggleFilterButton.Content = "Pause filter";
    }

    private void ApplyPreset(string hex, double opacityPercent)
    {
        ColorHexTextBox.Text = hex;
        _appliedColorHex = hex;
        FilterStrengthSlider.Value = opacityPercent;
        ValidationMessage.Visibility = Visibility.Collapsed;

        UpdateOverlayMode();
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (StrengthValueText is null || FilterStrengthSlider is null || _overlay is null)
        {
            return;
        }

        StrengthValueText.Text = $"{FilterStrengthSlider.Value:0}%";
        if (TryReadColor(out _))
        {
            _appliedColorHex = ColorHexTextBox.Text.Trim().TrimStart('#');
            UpdateOverlayMode();
        }
    }

    private void SoundThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (SoundThresholdValueText is null || SoundThresholdSlider is null)
        {
            return;
        }

        SoundThresholdValueText.Text = $"{SoundThresholdSlider.Value:0}%";
        _soundMonitor.SetThresholdPercent(SoundThresholdSlider.Value);
    }

    private void SoundMonitorButton_Click(object sender, RoutedEventArgs e)
    {
        if (_soundMonitor.IsRunning)
        {
            try
            {
                _soundMonitor.Stop();
            }
            catch (MmException exception)
            {
                SoundMonitorStatusText.Text = $"Microphone stop error: {exception.Message}";
                ShowMicrophoneError(exception.Message);
            }
            finally
            {
                _coolTintTimer.Stop();
                _soundTriggerActive = false;
                UpdateOverlayMode();
                SoundMonitorButton.Content = "Start microphone";
                MicrophoneLevelBar.Value = 0;
                SoundMonitorStatusText.Text = "Microphone is off.";
            }

            return;
        }

        _soundMonitor.SetThresholdPercent(SoundThresholdSlider.Value);
        try
        {
            _soundMonitor.Start();
            SoundMonitorButton.Content = "Stop listening";
            UpdateOverlayMode();
            SoundMonitorStatusText.Text = "Listening; filter stays off until a loud sound. Audio is not saved.";
        }
        catch (Exception exception) when (exception is MmException or InvalidOperationException)
        {
            SoundMonitorStatusText.Text = $"Microphone unavailable: {exception.Message}";
            ShowMicrophoneError(exception.Message);
        }
    }

    private void CalibrationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (PreviewImage is null || BlurSlider is null || SharpenSlider is null)
        {
            return;
        }

        UpdateCalibrationPreview();
        _overlay.SetBlur(BlurSlider.Value);
        _overlay.SetSharpen(SharpenSlider.Value);
    }

    private void ToggleFilterButton_Click(object sender, RoutedEventArgs e)
    {
        _filterEnabled = !_filterEnabled;
        UpdateOverlayMode();
        ToggleFilterButton.Content = _filterEnabled ? "Pause filter" : "Turn filter on";
    }

    private void ExitButton_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Application.Current.Shutdown();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        _coolTintTimer.Stop();
        try
        {
            _soundMonitor.Dispose();
        }
        catch (MmException exception)
        {
            ShowMicrophoneError(exception.Message);
        }

        var settings = new SavedSettings(
            _appliedColorHex,
            FilterStrengthSlider.Value,
            BlurSlider.Value,
            SharpenSlider.Value,
            _filterEnabled);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            System.Windows.MessageBox.Show(
                $"Settings could not be saved.\n\n{exception.Message}",
                "Screen filter settings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void Overlay_CaptureFailed(string message)
    {
        BlurSlider.Value = 0;
        SharpenSlider.Value = 0;
        System.Windows.MessageBox.Show(
            this,
            $"Whole-screen processing was stopped: {message}",
            "Screen filter",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private void SoundMonitor_LevelChanged(double peakPercent)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_soundMonitor.IsRunning)
            {
                MicrophoneLevelBar.Value = peakPercent;
            }
        }));
    }

    private void SoundMonitor_LoudSoundDetected()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_soundMonitor.IsRunning)
            {
                return;
            }

            _soundTriggerActive = true;
            UpdateOverlayMode();
            _coolTintTimer.Stop();
            _coolTintTimer.Start();
            SoundMonitorStatusText.Text = "Loud sound detected — cool tint active for 5 seconds.";
        }));
    }

    private void SoundMonitor_CaptureFailed(string message)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                _soundMonitor.Stop();
            }
            catch (MmException exception)
            {
                message = $"{message} Stop error: {exception.Message}";
            }

            _coolTintTimer.Stop();
            _soundTriggerActive = false;
            UpdateOverlayMode();
            SoundMonitorButton.Content = "Start microphone";
            SoundMonitorStatusText.Text = $"Microphone stopped: {message}";
            System.Windows.MessageBox.Show(
                this,
                $"Microphone monitoring stopped.\n\n{message}",
                "Sound-triggered tint",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }));
    }

    private void CoolTintTimer_Tick(object? sender, EventArgs e)
    {
        _soundTriggerActive = false;
        UpdateOverlayMode();
        if (_soundMonitor.IsRunning)
        {
            SoundMonitorStatusText.Text = "Listening; filter is off until another loud sound.";
        }
    }

    private void UpdateOverlayMode()
    {
        if (_soundMonitor.IsRunning)
        {
            if (_soundTriggerActive)
            {
                ApplySoundTriggeredTint();
                _overlay.SetFilterEnabled(true);
            }
            else
            {
                _overlay.SetFilterEnabled(false);
            }

            return;
        }

        if (_filterEnabled)
        {
            ApplyBaseTint();
            _overlay.SetFilterEnabled(true);
        }
        else
        {
            _overlay.SetFilterEnabled(false);
        }
    }

    private void ApplySoundTriggeredTint()
    {
        var rgb = uint.Parse(SoundTriggeredColorHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        _overlay.SetFilter(
            Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb),
            SoundTriggeredStrengthPercent);
    }

    private void ApplyBaseTint()
    {
        var rgb = uint.Parse(_appliedColorHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        _overlay.SetFilter(
            Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb),
            FilterStrengthSlider.Value);
    }

    private void ShowMicrophoneError(string message)
    {
        System.Windows.MessageBox.Show(
            this,
            $"Microphone monitoring could not continue.\n\n{message}",
            "Sound-triggered tint",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private void ApplyCurrentFilter()
    {
        if (TryReadColor(out var color))
        {
            _overlay.SetFilter(color, FilterStrengthSlider.Value);
        }
    }

    private bool TryReadColor(out Color color)
    {
        var hex = ColorHexTextBox.Text.Trim().TrimStart('#');
        if (IsValidColorHex(hex) &&
            uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return true;
        }

        color = Colors.Transparent;
        return false;
    }

    private static bool IsValidColorHex(string? hex) =>
        hex is { Length: 6 } &&
        uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _);

    private void UpdateCalibrationPreview()
    {
        var source = RenderSample();
        var previewPixels = ImageFilters.Blur(source, PreviewWidth, PreviewHeight, PreviewStride, (int)BlurSlider.Value);
        var pixels = ImageFilters.Sharpen(
            previewPixels,
            PreviewWidth,
            PreviewHeight,
            PreviewStride,
            SharpenSlider.Value);

        var bitmap = new WriteableBitmap(
            PreviewWidth,
            PreviewHeight,
            96,
            96,
            PixelFormats.Pbgra32,
            null);
        bitmap.WritePixels(new Int32Rect(0, 0, PreviewWidth, PreviewHeight), pixels, PreviewStride, 0);
        PreviewImage.Source = bitmap;
        BlurValueText.Text = $"{BlurSlider.Value:0} px";
        SharpenValueText.Text = $"{SharpenSlider.Value * 100:0}%";
    }

    private byte[] RenderSample()
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(Brushes.White, null, new Rect(0, 0, PreviewWidth, PreviewHeight));
            DrawSampleText(context, "Clarity preview", 30, 25, 30, FontWeights.Bold);
            DrawSampleText(context, "The quick brown fox jumps over the lazy dog.", 30, 83, 24, FontWeights.Normal);
            DrawSampleText(context, "0 O   1 l I   5 S   8 B     Read small text clearly.", 30, 137, 20, FontWeights.Normal);
        }

        var bitmap = new RenderTargetBitmap(
            PreviewWidth,
            PreviewHeight,
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var pixels = new byte[PreviewHeight * PreviewStride];
        bitmap.CopyPixels(pixels, PreviewStride, 0);
        return pixels;
    }

    private void DrawSampleText(
        DrawingContext context,
        string text,
        double x,
        double y,
        double fontSize,
        FontWeight fontWeight)
    {
        var formattedText = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(
                new FontFamily("Segoe UI"),
                FontStyles.Normal,
                fontWeight,
                FontStretches.Normal),
            fontSize,
            Brushes.Black,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        context.DrawText(formattedText, new Point(x, y));
    }

    private sealed record SavedSettings(
        string ColorHex,
        double FilterStrength,
        double Blur,
        double Sharpen,
        bool FilterEnabled);
}
