namespace Glass;

internal static class ImageFilters
{
    public static byte[] Blur(byte[] source, int width, int height, int stride, int radius)
    {
        var pixels = source;
        for (var iteration = 0; iteration < radius; iteration++)
        {
            pixels = BlurPass(pixels, width, height, stride, horizontal: true);
            pixels = BlurPass(pixels, width, height, stride, horizontal: false);
        }

        return pixels;
    }

    public static byte[] Sharpen(byte[] source, int width, int height, int stride, double amount)
    {
        if (amount <= 0)
        {
            return source;
        }

        var softened = Blur(source, width, height, stride, 1);
        var pixels = new byte[source.Length];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * stride + x * 4;
                for (var channel = 0; channel < 3; channel++)
                {
                    var sharpened = source[index + channel] +
                                    (source[index + channel] - softened[index + channel]) * amount;
                    pixels[index + channel] = (byte)Math.Clamp((int)Math.Round(sharpened), 0, 255);
                }

                pixels[index + 3] = source[index + 3];
            }
        }

        return pixels;
    }

    private static byte[] BlurPass(byte[] source, int width, int height, int stride, bool horizontal)
    {
        var pixels = new byte[source.Length];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var coordinate = horizontal ? x : y;
                var limit = horizontal ? width : height;
                var previous = Math.Max(0, coordinate - 1);
                var next = Math.Min(limit - 1, coordinate + 1);
                var centerIndex = y * stride + x * 4;
                var previousIndex = horizontal
                    ? y * stride + previous * 4
                    : previous * stride + x * 4;
                var nextIndex = horizontal
                    ? y * stride + next * 4
                    : next * stride + x * 4;

                for (var channel = 0; channel < 3; channel++)
                {
                    pixels[centerIndex + channel] = (byte)(
                        (source[previousIndex + channel] +
                         2 * source[centerIndex + channel] +
                         source[nextIndex + channel]) / 4);
                }

                pixels[centerIndex + 3] = source[centerIndex + 3];
            }
        }

        return pixels;
    }
}
