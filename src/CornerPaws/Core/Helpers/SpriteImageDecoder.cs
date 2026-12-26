using System.IO;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Helpers;

internal static class PictureTranslator
{
    internal static BitmapSource LoadEmbedded(long id, string action)
    {
        using Stream stream = typeof(PictureTranslator).Assembly.GetManifestResourceStream(
            $"CornerPaws.Data.Base.Pet-{id}-{action}.png");
        if (stream == null)
            return null;

        PngBitmapDecoder decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapFrame sheet = decoder.Frames[0];
        sheet.Freeze();

        return sheet;
    }
}