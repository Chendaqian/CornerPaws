using System;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Helpers;

/// <summary>
/// 解码内置宠物使用的文本位图格式
/// </summary>
internal static class PictureTranslator
{
    /// <summary>
    /// 把文本位图解码成冻结的位图
    /// </summary>
    /// <param name="text">第一行为尺寸，后续每行用空格分隔的十六进制颜色</param>
    /// <returns>解码后的位图</returns>
    /// <exception cref="InvalidDataException">文本格式或尺寸不合法</exception>
    public static BitmapSource DecodeSpriteImage(string text)
    {
        using StringReader reader = new StringReader(text);
        string[] dimensions = reader.ReadLine()?.Split('|');
        if (dimensions?.Length != 2 || !int.TryParse(dimensions[0], out int width) ||
            !int.TryParse(dimensions[1], out int height) || width < 1 || height < 1 || width > 8192 || height > 256)
        {
            throw new InvalidDataException();
        }

        int[] buffer = new int[width * height];
        Range[] columns = new Range[width + 1];
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<char> row = reader.ReadLine().AsSpan();
            if (row.Split(columns, ' ', StringSplitOptions.RemoveEmptyEntries) != width)
                throw new InvalidDataException();

            for (int x = 0; x < width; x++)
            {
                ReadOnlySpan<char> pixel = row[columns[x]];
                if (pixel.SequenceEqual("#t"))
                    continue;
                if (pixel.Length != 7 || pixel[0] != '#')
                    throw new InvalidDataException();

                buffer[(y * width) + x] = unchecked((int)0xff000000) |
                    int.Parse(pixel[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
        }

        BitmapSource bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, buffer, width * 4);
        bitmap.Freeze();

        return bitmap;
    }
}