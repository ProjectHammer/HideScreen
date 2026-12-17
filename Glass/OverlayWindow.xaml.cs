using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;

namespace Glass;

public partial class OverlayWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const uint WdaNone = 0x00000000;
    private const uint WdaExcludeFromCapture = 0x00000011;
    private readonly BlurEffect _blurEffect = new()
    {
        KernelType = KernelType.Gaussian,
        RenderingBias = RenderingBias.Performance
    };
    private readonly DispatcherTimer _captureTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(1000)
    };
    private bool _captureInProgress;
    private bool _captureExcluded;
    private bool _filterEnabled = true;
    private double _sharpenStrength;

    public OverlayWindow()
    {
        InitializeComponent();
        DesktopImage.Effect = _blurEffect;

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        SourceInitialized += ConfigureClickThrough;
        _captureTimer.Tick += CaptureTimer_Tick;
    }

    public event Action<string>? CaptureFailed;

    public void SetFilter(Color color, double opacityPercent)
    {
        var alpha = (byte)Math.Round(opacityPercent / 100 * 255);
        TintLayer.Fill = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
    }

    public void SetBlur(double radius)
    {
        _blurEffect.Radius = Math.Clamp(radius, 0, 16);
        UpdateCaptureState();
    }

    public void SetSharpen(double amount)
    {
        _sharpenStrength = Math.Clamp(amount, 0, 2);
        UpdateCaptureState();
    }

    public void SetFilterEnabled(bool enabled)
    {
        _filterEnabled = enabled;
        if (enabled)
        {
            Show();
            UpdateCaptureState();
        }
        else
        {
            _captureTimer.Stop();
            SetCaptureExclusion(false);
            DesktopImage.Source = null;
            Hide();
        }
    }

    private bool NeedsScreenProcessing =>
        _blurEffect.Radius > 0 || _sharpenStrength > 0;

    private void UpdateCaptureState()
    {
        if (!_filterEnabled || !NeedsScreenProcessing)
        {
            _captureTimer.Stop();
            DesktopImage.Source = null;
            SetCaptureExclusion(false);
            return;
        }

        if (!SetCaptureExclusion(true))
        {
            _blurEffect.Radius = 0;
            _sharpenStrength = 0;
            _captureTimer.Stop();
            DesktopImage.Source = null;
            return;
        }

        _captureTimer.Start();
    }

    private async void CaptureTimer_Tick(object? sender, EventArgs e)
    {
        if (_captureInProgress || !_filterEnabled || !IsVisible || !NeedsScreenProcessing)
        {
            return;
        }

        _captureInProgress = true;
        string? failureMessage = null;
        try
        {
            var sharpenStrength = _sharpenStrength;
            var frame = await Task.Run(() => ScreenCapture.Capture(sharpenStrength));
            if (_filterEnabled && NeedsScreenProcessing)
            {
                DesktopImage.Source = frame;
            }
        }
        catch (ExternalException exception)
        {
            ResetScreenProcessing();
            failureMessage = exception.Message;
        }
        catch (ArgumentException exception)
        {
            ResetScreenProcessing();
            failureMessage = exception.Message;
        }
        finally
        {
            _captureInProgress = false;
        }

        if (failureMessage is not null)
        {
            CaptureFailed?.Invoke(failureMessage);
        }
    }

    private void ResetScreenProcessing()
    {
        _blurEffect.Radius = 0;
        _sharpenStrength = 0;
        UpdateCaptureState();
    }

    private void ConfigureClickThrough(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        Marshal.SetLastPInvokeError(0);
        var style = GetWindowLong(handle, GwlExStyle);
        var lastError = Marshal.GetLastWin32Error();
        if (style == 0 && lastError != 0)
        {
            throw new Win32Exception(lastError);
        }

        Marshal.SetLastPInvokeError(0);
        var previousStyle = SetWindowLong(
            handle,
            GwlExStyle,
            style | WsExTransparent | WsExToolWindow | WsExNoActivate);
        lastError = Marshal.GetLastWin32Error();
        if (previousStyle == 0 && lastError != 0)
        {
            throw new Win32Exception(lastError);
        }
    }

    private bool SetCaptureExclusion(bool excluded)
    {
        if (_captureExcluded == excluded)
        {
            return true;
        }

        var handle = new WindowInteropHelper(this).Handle;
        var affinity = excluded ? WdaExcludeFromCapture : WdaNone;
        Marshal.SetLastPInvokeError(0);
        if (SetWindowDisplayAffinity(handle, affinity))
        {
            _captureExcluded = excluded;
            return true;
        }

        var error = Marshal.GetLastWin32Error();
        CaptureFailed?.Invoke(new Win32Exception(error).Message);
        return false;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong(nint handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern int SetWindowLong(nint handle, int index, int value);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowDisplayAffinity(nint handle, uint affinity);
}
