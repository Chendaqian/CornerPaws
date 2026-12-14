using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Helpers;

/// <summary>
/// 把 GIF 动画合成为可用于动画播放的横向精灵表
/// </summary>
internal static class GifSpriteSheet
{
    private const int FrameWidth = 48;

    /// <summary>
    /// 校验 GIF 的画布和帧数，读取目录时无需合成每一帧
    /// </summary>
    internal static int ReadFrameCount(string path)
    {
        using FileStream stream = File.OpenRead(path);
        GifBitmapDecoder decoder = Open(stream, out _, out _, out _);

        return decoder.Frames.Count;
    }

    private static GifBitmapDecoder Open(FileStream stream, out int width, out int height, out int rows)
    {
        if (stream.Length > 8 * 1024 * 1024)
            throw new InvalidDataException();

        GifBitmapDecoder decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);
        BitmapMetadata metadata = decoder.Metadata;
        width = Convert.ToInt32(metadata.GetQuery("/logscrdesc/Width"));
        height = Convert.ToInt32(metadata.GetQuery("/logscrdesc/Height"));
        if (width is < 1 or > 1024 || height is < 1 or > 1024 || decoder.Frames.Count is < 1 or > 128)
            throw new InvalidDataException();

        rows = Math.Max(1, (int)Math.Round(FrameWidth * (double)height / width));
        if (rows > 128)
            throw new InvalidDataException();

        return decoder;
    }

    /// <summary>
    /// 合成 GIF 缩略精灵表，目录图标只取待机首帧
    /// </summary>
    internal static BitmapSource Load(string path, out int count, bool iconOnly = false)
    {
        using FileStream stream = File.OpenRead(path);
        GifBitmapDecoder decoder = Open(stream, out int width, out int height, out int rows);
        count = decoder.Frames.Count;
        int frames = iconOnly ? 1 : count;
        int stride = FrameWidth * frames;
        int[] pixels = new int[stride * rows];
        int[] canvas = new int[FrameWidth * rows];
        int[] buffer = new int[width * height];
        // 局部帧依赖上一帧，只保留缩略画布。
        for (int index = 0; index < frames; index++)
        {
            BitmapFrame frame = decoder.Frames[index];
            BitmapMetadata info = (BitmapMetadata)frame.Metadata;
            int left = Convert.ToInt32(info.GetQuery("/imgdesc/Left"));
            int top = Convert.ToInt32(info.GetQuery("/imgdesc/Top"));
            int disposal = Convert.ToInt32(info.GetQuery("/grctlext/Disposal"));
            int w = frame.PixelWidth;
            int h = frame.PixelHeight;
            if (w + left > width || h + top > height)
                throw new InvalidDataException();

            FormatConvertedBitmap converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            converted.CopyPixels(buffer, w * 4, 0);
            for (int y = 0; y < rows; y++)
            {
                int sourceY = (((2 * y) + 1) * height / (2 * rows)) - top;
                for (int x = 0; x < FrameWidth; x++)
                {
                    int sourceX = (((2 * x) + 1) * width / (2 * FrameWidth)) - left;
                    int offset = (y * FrameWidth) + x;
                    int color = canvas[offset];
                    if ((uint)sourceX < w && (uint)sourceY < h)
                    {
                        int pixel = buffer[(sourceY * w) + sourceX];
                        if ((pixel >>> 24) != 0)
                            color = pixel;
                        if (disposal != 3)
                            canvas[offset] = disposal == 2 ? 0 : color;
                    }
                    pixels[(y * stride) + (index * FrameWidth) + x] = color;
                }
            }
        }
        BitmapSource sheet = BitmapSource.Create(stride, rows, 96, 96, PixelFormats.Bgra32, null, pixels, stride * 4);
        sheet.Freeze();

        return sheet;
    }
}
