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
    /// <summary>
    /// 加载 GIF 并生成缩略精灵表
    /// </summary>
    /// <param name="path">GIF 文件路径</param>
    /// <param name="count">输出的帧数</param>
    /// <returns>冻结后的精灵表</returns>
    internal static BitmapSource Load(string path, out int count)
    {
        using FileStream stream = File.OpenRead(path);
        if (stream.Length > 8 * 1024 * 1024)
            throw new InvalidDataException();

        GifBitmapDecoder decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        BitmapMetadata metadata = decoder.Metadata;
        int width = Convert.ToInt32(metadata.GetQuery("/logscrdesc/Width"));
        int height = Convert.ToInt32(metadata.GetQuery("/logscrdesc/Height"));
        count = decoder.Frames.Count;
        if (width is < 1 or > 1024 || height is < 1 or > 1024 || count is < 1 or > 128)
            throw new InvalidDataException();

        // GIF 的局部帧依赖上一帧。只合成缩略画布，避免给每只宠物缓存原尺寸的所有帧
        const int size = 48;
        int rows = Math.Max(1, (int)Math.Round(size * (double)height / width));
        if (rows > 128)
            throw new InvalidDataException();

        int stride = size * count;
        int[] pixels = new int[stride * rows];
        int[] canvas = new int[size * rows];
        int[] buffer = new int[width * height];
        for (int index = 0; index < count; index++)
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
                for (int x = 0; x < size; x++)
                {
                    int sourceX = (((2 * x) + 1) * width / (2 * size)) - left;
                    int offset = (y * size) + x;
                    int color = canvas[offset];
                    if ((uint)sourceX < w && (uint)sourceY < h)
                    {
                        int pixel = buffer[(sourceY * w) + sourceX];
                        if ((pixel >>> 24) != 0)
                            color = pixel;
                        if (disposal != 3)
                            canvas[offset] = disposal == 2 ? 0 : color;
                    }
                    pixels[(y * stride) + (index * size) + x] = color;
                }
            }
        }
        BitmapSource sheet = BitmapSource.Create(stride, rows, 96, 96, PixelFormats.Bgra32, null, pixels, stride * 4);
        sheet.Freeze();

        return sheet;
    }
}