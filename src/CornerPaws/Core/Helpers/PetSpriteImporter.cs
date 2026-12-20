using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Helpers;

internal static class PetSpriteImporter
{
    internal const int MaxBytes = 8 * 1024 * 1024;

    internal static (BitmapSource Sheet, int Count, double Fps) Read(string[] paths)
    {
        if (paths.Length is < 1 or > 256)
            throw new InvalidDataException(App.Text("EditorLimits"));
        if (paths.Length == 1 && Path.GetExtension(paths[0]).Equals(".gif", StringComparison.OrdinalIgnoreCase))
            return ReadGif(paths[0]);

        string[] sorted = paths.OrderBy(path => Regex.Replace(Path.GetFileName(path), "[0-9]+",
            match => match.Value.PadLeft(20, '0')), StringComparer.OrdinalIgnoreCase).ToArray();
        BitmapSource[] frames = new BitmapSource[sorted.Length];
        for (int index = 0; index < sorted.Length; index++)
        {
            using FileStream input = Open(sorted[index]);
            PngBitmapDecoder decoder = new PngBitmapDecoder(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);
            BitmapSource image = decoder.Frames[0];
            if (image.PixelWidth > 8192 / sorted.Length || image.PixelHeight > 256 ||
                (sorted.Length > 1 && image.PixelWidth > 256))
                throw new InvalidDataException(App.Text("EditorLimits"));
            if (index > 0 && (image.PixelWidth != frames[0].PixelWidth || image.PixelHeight != frames[0].PixelHeight))
                throw new InvalidDataException(App.Text("EditorDimensions"));

            if (sorted.Length == 1)
            {
                int count = 1;
                if (image.PixelWidth > 256)
                {
                    count = image.PixelWidth % image.PixelHeight == 0 && image.PixelWidth / image.PixelHeight <= 256
                        ? image.PixelWidth / image.PixelHeight
                        : Enumerable.Range(2, 255).FirstOrDefault(n => CanSplit(image, n));
                    if (count == 0)
                        throw new InvalidDataException(App.Text("EditorLimits"));
                }

                return (Copy(image), count, 8);
            }
            frames[index] = Copy(image);
        }

        return (Join(frames), frames.Length, 8);
    }

    private static FileStream Open(string path)
    {
        if (new FileInfo(path).Length > MaxBytes)
            throw new InvalidDataException(App.Text("EditorLimits"));

        return File.OpenRead(path);
    }

    internal static bool CanSplit(BitmapSource sheet, int count) =>
        count is >= 1 and <= 256 && sheet.PixelHeight <= 256 && sheet.PixelWidth <= 8192 &&
        sheet.PixelWidth % count == 0 && sheet.PixelWidth / count <= 256;

    private static BitmapSource Copy(BitmapSource source)
    {
        FormatConvertedBitmap converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int[] pixels = new int[source.PixelWidth * source.PixelHeight];
        converted.CopyPixels(pixels, source.PixelWidth * 4, 0);

        return Bitmap(pixels, source.PixelWidth, source.PixelHeight);
    }

    private static BitmapSource Bitmap(int[] pixels, int width, int height)
    {
        BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        image.Freeze();

        return image;
    }

    internal static BitmapSource Join(BitmapSource[] frames)
    {
        int width = frames[0].PixelWidth;
        int height = frames[0].PixelHeight;
        int stride = width * frames.Length;
        int[] pixels = new int[stride * height];
        for (int index = 0; index < frames.Length; index++)
        {
            FormatConvertedBitmap frame = new FormatConvertedBitmap(frames[index], PixelFormats.Bgra32, null, 0);
            frame.CopyPixels(pixels, stride * 4, index * width);
        }

        return Bitmap(pixels, stride, height);
    }

    private static (BitmapSource, int, double) ReadGif(string path)
    {
        using FileStream input = Open(path);
        GifBitmapDecoder decoder = new GifBitmapDecoder(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);
        int width = Convert.ToInt32(decoder.Metadata.GetQuery("/logscrdesc/Width"));
        int height = Convert.ToInt32(decoder.Metadata.GetQuery("/logscrdesc/Height"));
        int count = decoder.Frames.Count;
        if (width is < 1 or > 256 || height is < 1 or > 256 || count is < 1 or > 256 || width * count > 8192)
            throw new InvalidDataException(App.Text("EditorLimits"));

        int[] canvas = new int[width * height];
        BitmapSource[] frames = new BitmapSource[count];
        int[] delays = new int[count];
        for (int index = 0; index < count; index++)
        {
            BitmapFrame frame = decoder.Frames[index];
            BitmapMetadata metadata = (BitmapMetadata)frame.Metadata;
            int left = Convert.ToInt32(metadata.GetQuery("/imgdesc/Left"));
            int top = Convert.ToInt32(metadata.GetQuery("/imgdesc/Top"));
            int disposal = Convert.ToInt32(metadata.GetQuery("/grctlext/Disposal"));
            int delay = Convert.ToInt32(metadata.GetQuery("/grctlext/Delay"));
            delays[index] = delay > 0 ? delay : 10;
            int w = frame.PixelWidth;
            int h = frame.PixelHeight;
            if (left < 0 || top < 0 || w + left > width || h + top > height)
                throw new InvalidDataException(App.Text("EditorLimits"));

            int[] buffer = new int[w * h];
            new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0).CopyPixels(buffer, w * 4, 0);
            int[] composed = (int[])canvas.Clone();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int pixel = buffer[y * w + x];
                    int position = (top + y) * width + left + x;
                    if ((pixel >>> 24) != 0)
                        composed[position] = pixel;
                    if (disposal != 3) // 3 恢复上一帧，2 清空局部区域
                        canvas[position] = disposal == 2 ? 0 : composed[position];
                }
            }
            frames[index] = Bitmap(composed, width, height);
        }

        // 等间隔精灵图用重复帧保留不等长的 GIF 停顿，超出容量时保留总时长
        int unit = delays[0];
        foreach (int delay in delays)
        {
            int remainder = delay;
            while (remainder > 0)
                (unit, remainder) = (remainder, unit % remainder);
        }

        int duration = delays.Sum();
        int length = duration / unit;
        if (length != count && unit >= 4 && length <= 256 && length * width <= 8192)
        {
            frames = frames.SelectMany((frame, index) => Enumerable.Repeat(frame, delays[index] / unit)).ToArray();
            count = length;
        }

        return (Join(frames), count, Math.Min(30, Math.Round(count * 100.0 / duration, 3)));
    }
}