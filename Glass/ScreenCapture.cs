using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrawingPixelFormat = System.Drawing.Imaging.PixelFormat;

namespace Glass;

internal static class ScreenCapture
{
    public static BitmapSource Capture(double sharpenAmount)
    {
        var bounds = System.Windows.Forms.SystemInformation.VirtualScreen;
        using var bitmap = new Bitmap(bounds.Width, bounds.Height, DrawingPixelFormat.Format32bppPArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(
                bounds.Left,
                bounds.Top,
                0,
                0,
                bounds.Size,
                CopyPixelOperation.SourceCopy);
        }

        var rectangle = new Rectangle(0, 0, bounds.Width, bounds.Height);
        var data = bitmap.LockBits(rectangle, ImageLockMode.ReadOnly, DrawingPixelFormat.Format32bppPArgb);
        try
        {
            var stride = Math.Abs(data.Stride);
            var pixels = new byte[stride * bounds.Height];
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            pixels = ImageFilters.Sharpen(pixels, bounds.Width, bounds.Height, stride, sharpenAmount);

            var frame = BitmapSource.Create(
                bounds.Width,
                bounds.Height,
                96,
                96,
                PixelFormats.Pbgra32,
                null,
                pixels,
                stride);
            frame.Freeze();
            return frame;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }
}
